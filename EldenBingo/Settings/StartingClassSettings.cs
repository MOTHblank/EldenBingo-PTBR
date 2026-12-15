using EldenBingoCommon;

namespace EldenBingo.Settings
{
    internal static class StartingClassSettings
    {
        // Match the NumericUpDown range in GameSettingsControl.
        internal const int MinCount = 1;
        internal const int MaxCount = 10;

        internal static (HashSet<EldenRingClasses> Classes, int Count) Parse(string? storedClasses, int requestedCount)
        {
            var classes = new HashSet<EldenRingClasses>();
            if (storedClasses != null)
            {
                foreach (var token in storedClasses.Split(','))
                {
                    if (int.TryParse(token, out int value) &&
                        Enum.IsDefined((EldenRingClasses)value))
                    {
                        classes.Add((EldenRingClasses)value);
                    }
                }
            }

            // SaveToSettings writes exactly "" for an intentional empty selection.
            // A null or nonempty value with no valid entries is corrupt instead.
            if (classes.Count == 0 && storedClasses != string.Empty)
                classes.UnionWith(Enum.GetValues<EldenRingClasses>());

            // Keep an empty selection empty. The UI still requires a count >= 1;
            // the server already draws no classes when the pool is empty.
            int maxCount = Math.Clamp(classes.Count, MinCount, MaxCount);
            return (classes, Math.Clamp(requestedCount, MinCount, maxCount));
        }
    }
}
