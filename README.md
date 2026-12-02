# Manifest Sync Plugin (Playnite 11)

Playnite 11 desktop extension for importing and updating GameBox v3 manifest files (`manifest.json`) and local processed artwork directly into Playnite's library database.

## Features
- Native Playnite 11 extension integration (`Playnite.SDK` `11.0.0`, `net10.0-windows`) styled with Playnite's active theme brushes and controls.
- Reads GameBox v3 manifests and maps `Name`, `InstallDirectory`, `InstallState`, `InstallSize`, `Favorite`, `Hidden`, `CompletionStatus`, `ReleaseDate`, `CriticScore`, `CommunityScore`, `Platforms`, `Sources`, `Companies` (developers/publishers), `Genres`, `Features` (`features` + `play_modes`), `Tags`, `Series`, `AgeRatings`, `Regions`, `Links`, `GameDescriptions` (HTML/Markdown), `FileGameAction` entries (`application_path`, `config_app_path`, `addl_apps`), and artwork (`DesktopIcon`, `DesktopCover`, `DesktopBackground`).
- Tracks stable identities via Playnite `ExternalIdentifiers` (`gamebox.global`, `gamebox.source`, `gamebox.game`, `gamebox.platform`, `gamebox.metadata`, `gamebox.media`) with fallback matching on `(Source, LibraryGameId)`, normalized `InstallDirectory`, and normalized `Title + Platform`.
- Native Settings tab (`Add-ons -> Generic -> Manifest Sync Plugin`) for configuring `config.json` manifest sources, plus App Menu (`Extensions`) and Game Context Menu (`Manifest Sync Plugin`) actions (`Game Data & Media`, `Game Data Only`, `Media Only`).

## Setup & Configuration
1. Build in Release configuration (`dotnet build -c Release`) or deploy the contents of `releases/Manifest Sync Plugin/` to `<Playnite>\UserData\Extensions\DropDrive.ManifestSync\`.
2. Run `setup.bat` (or let first launch initialize `config.json` from `config.dist.json`) and configure your `manifest.json` paths via `config.json` or Playnite Settings.

## Testing
```bash
dotnet test tests/PlayniteManifestSyncPlugin.Tests/PlayniteManifestSyncPlugin.Tests.csproj -c Release
```
