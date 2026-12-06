# Loading Tips

A Dalamud plugin for FINAL FANTASY XIV that shows a short tip on loading screens: practical role and duty tips, spoiler-safe lore about where you're going, and some affectionate community humor. English and Hungarian.

## Installing

1. In game, open `/xlsettings` → Experimental.
2. Under Custom Plugin Repositories, add `https://github.com/maymakeit/ffxiv-loading-tips/releases/latest/download/repo.json`, tick Enabled and save.
3. Open `/xlplugins`, search for Loading Tips and install it. Type `/tips` to open the settings.

Updates arrive through `/xlplugins` like any other plugin.

## Releasing

No version bump in the code is needed. Push a tag like `v0.2.0` and the Release workflow builds the plugin with that version, then publishes a GitHub release with `latest.zip` and `repo.json`. The repo URL above always points at the newest release.

## Building

1. Install the .NET 10 SDK and XIVLauncher, and launch the game once with Dalamud so the dev assemblies exist.
2. `dotnet build LoadingTips/LoadingTips.csproj -c Release`
3. In game, open `/xlsettings` → Experimental, add the full path to `LoadingTips/bin/x64/Release/LoadingTips/LoadingTips.dll` as a dev plugin location, then enable it in `/xlplugins` → Dev Tools.

CI builds every pull request on Windows against the latest Dalamud.

## Contributing

New tips and translations are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md).
