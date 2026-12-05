# Loading Tips

A Dalamud plugin for FINAL FANTASY XIV that shows a short tip on loading screens: practical role and duty tips, spoiler-safe lore about where you're going, and some affectionate community humor. English and Hungarian.

## Status

Early development. Type `/tips` in game to open the settings.

## Building

1. Install the .NET 10 SDK and XIVLauncher, and launch the game once with Dalamud so the dev assemblies exist.
2. `dotnet build LoadingTips/LoadingTips.csproj -c Release`
3. In game, open `/xlsettings` → Experimental, add the full path to `LoadingTips/bin/x64/Release/LoadingTips/LoadingTips.dll` as a dev plugin location, then enable it in `/xlplugins` → Dev Tools.

CI builds every pull request on Windows against the latest Dalamud.

## Contributing

New tips and translations are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md).
