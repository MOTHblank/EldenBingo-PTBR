# Upstream synchronization — 2026-12-15

Upstream: [awsker/EldenBingo at `1630bf5`](https://github.com/awsker/EldenBingo/commit/1630bf55d7c5c276ddc542a197ee693c1e21ea13).

This reconciliation records the upstream main history after the functional changes were integrated in PRs #11–#15. The merge deliberately preserves the fork's already-integrated tree rather than reapplying changes or replacing fork-only features.

| Upstream work | Fork integration |
| --- | --- |
| Invalid packet handling, connection retry and hosting port | #11, with bounded complete reads, connection cleanup and legacy port migration |
| Dependency and networking updates | #12, MessagePack 3.1.11, Newtonsoft.Json 13.0.4, NAudio 2.4.0 and formatter validation |
| SFML.Net 3.0 | #13, including fork-specific trails and stale-coordinate labels |
| PT-BR compatibility | #14, including dialog captions and regression tests |
| Dependency monitoring | #15, covering the test project too |

## Deliberate differences

- Keep ServiceController and Configuration.CommandLine at 10.0.12 rather than upstream 11.0.1, pending a separately verified major upgrade on .NET 8.
- Keep the fork's Dependabot grouping and major-version review policy. Do not add upstream CodeQL or dependency-review workflows.
- Keep independent hosting-port migration, endpoint disposal, complete packet framing, formatter validation and the fork's dual-stack networking.
- Preserve PT-BR/English UI, player trails, stale-coordinate labels, map controls, crash handling, tests and fork release automation.
- Keep release version 0.19.0.6; this reconciliation has no functional code changes.

## Release gate (not yet executed)

Run on Windows with the .NET 8 SDK, from the repository root:

```powershell
dotnet restore EldenBingo.sln
dotnet build EldenBingo.sln -c Release
dotnet test EldenBingo.Tests/EldenBingo.Tests.csproj -c Release
dotnet list EldenBingo.sln package --vulnerable --include-transitive
dotnet publish EldenBingo/EldenBingo.csproj -c Release -r win-x64 --self-contained false -o ./release
dotnet publish EldenBingoServerStandalone/EldenBingoServerStandalone.csproj -c Release -r win-x64 --self-contained false -o ./release-server
```

Before tagging or publishing, verify both packaged executables, native SFML DLL loading, map input and rendering (including player trails), PT-BR/English switching, class selection, legacy hosting-port migration, connection/reconnection, and isolated rejection of malformed or truncated frames. Test matching client/server versions; the existing protocol requires exact version agreement.

Git history synchronization does not establish build or runtime compatibility. No release should be published on the strength of source review alone.
