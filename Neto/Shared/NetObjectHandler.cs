using MessagePack;
using MessagePack.Formatters;
using MessagePack.Resolvers;
using System.Net;
using System.Reflection;

namespace Neto.Shared
{
    public class NetObjectHandler<CM> where CM : ClientModel
    {
        private ISet<Assembly> _assemblies;
        private IDictionary<string, TypeContainer<CM>> _eventDispatchers;

        private PacketResolver _packetResolver;
        private MessagePackSerializerOptions _cachedOptions;

        public NetObjectHandler()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            _assemblies = new HashSet<Assembly>();
            _eventDispatchers = new Dictionary<string, TypeContainer<CM>>();
            RegisterType(typeof(ServerRegisterAccepted));
            RegisterType(typeof(ServerRegisterDenied));
            RegisterType(typeof(ClientRegister));
            RegisterType(typeof(ServerKicked));
            RegisterType(typeof(KeepAlive));

            _packetResolver = new PacketResolver((s) => GetOrRegisterDispatcher(s)?.Type);
            _cachedOptions = new MessagePackSerializerOptions(_packetResolver).WithCompression(MessagePackCompression.Lz4BlockArray);
        }

        public event EventHandler<StringEventArgs>? OnError;

        public event EventHandler<StringEventArgs>? OnStatus;

        public static string NameFromType(Type type)
        {
            return type?.FullName ?? throw new ArgumentNullException(nameof(type));
        }

        public void RegisterAssembly(Assembly a)
        {
            _assemblies.Add(a);
        }

        public void RegisterType(Type type)
        {
            GetOrRegisterDispatcher(type);
        }

        public void AddListener<T>(Func<CM?, T, Task> func)
        {
            var typeName = NameFromType(typeof(T));
            if (!_eventDispatchers.TryGetValue(typeName, out TypeContainer<CM>? dispatcher))
            {
                _eventDispatchers.Add(typeName, dispatcher = new TypeContainer<CM, T>());
            }
            if (dispatcher is TypeContainer<CM, T> tct)
            {
                tct.OnDispatch += func;
            }
        }

        public void RemoveListener<T>(Func<CM?, T, Task> func)
        {
            var typeName = NameFromType(typeof(T));
            if (_eventDispatchers.TryGetValue(typeName, out TypeContainer<CM>? dispatcher) && dispatcher is TypeContainer<CM, T> tct)
            {
                tct.OnDispatch -= func;
            }
        }

        protected async Task<Packet?[]> ReadPackets(Stream stream, CancellationTokenSource cancelToken)
        {
            const int MaxPacketSize = 256 * 1024; // 256 KB max frame size
            try
            {
                byte[] header = new byte[4];
                await stream.ReadExactlyAsync(header, cancelToken.Token);
                var numBytes = BitConverter.ToInt32(header, 0);

                // Invalid client input is a connection-level event, not a fatal server error.
                if (numBytes <= 0 || numBytes > MaxPacketSize)
                {
                    cancelToken.Cancel();
                    FireOnStatus("Invalid packet length. Dropping connection...");
                    return Array.Empty<Packet?>();
                }

                var payload = new byte[numBytes];
                await stream.ReadExactlyAsync(payload, cancelToken.Token);
                return readPackets(payload, payload.Length);
            }
            catch (OperationCanceledException) when (cancelToken.IsCancellationRequested)
            {
                return Array.Empty<Packet?>();
            }
            catch (IOException)
            {
                // A truncated frame or closed transport cannot be safely resumed.
                cancelToken.Cancel();
                return Array.Empty<Packet?>();
            }
        }

        private Packet?[] readPackets(byte[] bytes, long len)
        {
            var packets = new List<Packet?>();
            try
            {
                var messagePackReader = new MessagePackReader(bytes);
                while (!messagePackReader.End && messagePackReader.Consumed < len)
                {
                    var p = MessagePackSerializer.Deserialize<Packet>(ref messagePackReader, _cachedOptions);
                    packets.Add(p);
                }
            }
            catch (MessagePackSerializationException)
            {
                packets.Add(null);
            }
            return packets.ToArray();
        }

        protected virtual async Task DispatchObjects(CM? sender, IEnumerable<object> objects)
        {
            foreach (var o in objects)
            {
                try
                {
                    var dispatcher = GetOrRegisterDispatcher(o.GetType());
                    if (dispatcher != null)
                        await dispatcher.Dispatch(sender, o);
                } 
                catch(Exception ex)
                {
                    FireOnError($"Exception when dispatching event {o.GetType().Name}: {ex.Message}");
                }
            }
        }

        protected MessagePackSerializerOptions GetMessagePackOptions()
        {
            return _cachedOptions;
        }

        protected void FireOnStatus(string message)
        {
            OnStatus?.Invoke(this, new StringEventArgs(message));
        }

        protected void FireOnError(string message)
        {
            OnError?.Invoke(this, new StringEventArgs(message));
        }

        protected TypeContainer<CM>? GetOrRegisterDispatcher(Type type)
        {
            var typeName = NameFromType(type);
            if (!_eventDispatchers.TryGetValue(typeName, out var dispatcher))
            {
                var typeContainer = typeof(TypeContainer<,>);
                var constructedListType = typeContainer.MakeGenericType(typeof(CM), type);
                try
                {
                    var d = Activator.CreateInstance(constructedListType);
                    if (d != null)
                    {
                        dispatcher = (TypeContainer<CM>)d;
                        _eventDispatchers.Add(typeName, dispatcher);
                    }
                }
                catch (Exception)
                {
#if DEBUG
                    throw;
#endif
                } //Suppress all exceptions when creating instance, and ignore this object, because I'm lazy
            }
            return dispatcher;
        }

        protected TypeContainer<CM>? GetOrRegisterDispatcher(string typeName)
        {
            if (_eventDispatchers.TryGetValue(typeName, out var dispatcher))
            {
                return dispatcher;
            }
            var type = resolveType(typeName);
            if (type != null)
            {
                return GetOrRegisterDispatcher(type);
            }
            throw new ApplicationException($"Could not resolve type {typeName}");
        }

        private Type? resolveType(string typeName)
        {
            foreach (var a in _assemblies)
            {
                var t = a.GetType(typeName);
                if (t != null)
                    return t;
            }
            return null;
        }

        private class PacketResolver : IFormatterResolver
        {
            private Func<string, Type?> _typeFromStringFunc;
            private IMessagePackFormatter<Packet?>? _cachedFormatter;

            public PacketResolver(Func<string, Type?> getTypeFromStringFunc)
            {
                _typeFromStringFunc = getTypeFromStringFunc;
            }

            public IMessagePackFormatter<T>? GetFormatter<T>()
            {
                if (typeof(T) == typeof(Packet))
                {
                    if (_cachedFormatter == null)
                    {
                        _cachedFormatter = new PacketFormatter(_typeFromStringFunc);
                    }
                    return (IMessagePackFormatter<T>)_cachedFormatter;
                }
                return ContractlessStandardResolver.Instance.GetFormatter<T>();
            }
        }
    }
}