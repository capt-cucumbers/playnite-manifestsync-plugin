using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Playnite;
using PlayniteManifestSyncPlugin.Views;

namespace PlayniteManifestSyncPlugin
{
    public sealed class ManifestSyncPlugin : Plugin
    {
        public const string PluginExtensionId = "DropDrive.ManifestSync";
        private const string AppMenuDescriptorId = "DropDrive.ManifestSync.AppMenu";
        private const string GameMenuDescriptorId = "DropDrive.ManifestSync.GameMenu";

        private IPlayniteApi? _api;
        private ILogger? _logger;

        public override async Task InitializeAsync(InitializeArgs args)
        {
            _api = args.Api;
            _logger = _api.GetLogger(nameof(ManifestSyncPlugin), "manifestsync.log");
            ConfigManager.Initialize(args.PluginInstallDir);
            await base.InitializeAsync(args);
        }

        public override Task<PluginSettingsHandler?> GetSettingsHandlerAsync(GetSettingsHandlerArgs args)
        {
            if (_api == null)
            {
                throw new InvalidOperationException("Plugin has not been initialized.");
            }
            return Task.FromResult<PluginSettingsHandler?>(new ManifestSyncSettingsHandler(_api));
        }

        public override ICollection<MenuItemDescriptor> GetAppMenuItemDescriptors(GetAppMenuItemDescriptorsArgs args)
        {
            return new List<MenuItemDescriptor>
            {
                new MenuItemDescriptor(AppMenuDescriptorId, "Manifest Sync Plugin")
            };
        }

        public override ICollection<MenuItemImpl> GetAppMenuItems(GetAppMenuItemsArgs args)
        {
            if (_api == null || !string.Equals(args.ItemId, AppMenuDescriptorId, StringComparison.Ordinal))
            {
                return Array.Empty<MenuItemImpl>();
            }

            var icon = IconHelper.GetUiIcon();
            var children = new List<MenuItemImpl>
            {
                new MenuItemImpl("Open Manifest Sync Window...", _ => OpenSyncWindow(), null, icon),
                MenuItemImpl.Separator,
                new MenuItemImpl("Sync All: Game Data & Media", _ => RunBulkSyncAsync(true, true)),
                new MenuItemImpl("Sync All: Game Data Only", _ => RunBulkSyncAsync(true, false)),
                new MenuItemImpl("Sync All: Media Only", _ => RunBulkSyncAsync(false, true))
            };

            return new List<MenuItemImpl>
            {
                new MenuItemImpl("Manifest Sync Plugin", children) { Icon = icon }
            };
        }

        public override ICollection<MenuItemDescriptor> GetGameMenuItemDescriptors(GetGameMenuItemDescriptorsArgs args)
        {
            return new List<MenuItemDescriptor>
            {
                new MenuItemDescriptor(GameMenuDescriptorId, "Manifest Sync Plugin")
            };
        }

        public override ICollection<MenuItemImpl> GetGameMenuItems(GetGameMenuItemsArgs args)
        {
            if (_api == null || !string.Equals(args.ItemId, GameMenuDescriptorId, StringComparison.Ordinal))
            {
                return Array.Empty<MenuItemImpl>();
            }

            var selectedGames = args.Games?.ToList() ?? _api.MainView.GetSelectedGames().ToList();
            if (selectedGames.Count == 0)
            {
                return Array.Empty<MenuItemImpl>();
            }

            var icon = IconHelper.GetUiIcon();
            var children = new List<MenuItemImpl>
            {
                new MenuItemImpl("Sync Game Data & Media", _ => RunSelectedGamesSyncAsync(selectedGames, true, true), null, icon),
                new MenuItemImpl("Sync Game Data Only", _ => RunSelectedGamesSyncAsync(selectedGames, true, false)),
                new MenuItemImpl("Sync Game Media Only", _ => RunSelectedGamesSyncAsync(selectedGames, false, true))
            };

            return new List<MenuItemImpl>
            {
                new MenuItemImpl("Manifest Sync Plugin", children) { Icon = icon }
            };
        }

        private void OpenSyncWindow()
        {
            if (_api == null)
            {
                return;
            }

            var window = _api.CreateWindow(new WindowCreationOptions
            {
                ShowMinimizeButton = false,
                ShowMaximizeButton = true,
                ShowCloseButton = true,
                SavePositionId = "DropDrive.ManifestSync.SyncWindow",
                SaveSize = true,
                DefaultWidth = 920,
                DefaultHeight = 600
            });
            window.Title = "Manifest Sync Plugin";
            window.Content = new SyncWindowView(_api, PluginExtensionId);
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            window.ShowDialog();
        }

        private async Task RunBulkSyncAsync(bool syncGames, bool syncMedia)
        {
            if (_api == null)
            {
                return;
            }

            var sources = ConfigManager.LoadSources();
            ConfigManager.ValidateManifests(sources);
            if (!sources.Any(s => s.IsValid))
            {
                await _api.Dialogs.ShowMessageAsync(
                    "No valid manifest sources are configured. Open Manifest Sync Plugin to configure sources.",
                    "Manifest Sync Plugin",
                    MessageBoxButtons.OK,
                    MessageBoxSeverity.Information,
                    Playnite.MessageBoxResult.OK);
                return;
            }

            var gateway = new PlayniteApiLibraryGateway(_api);
            SyncResult? result = null;
            var progress = await _api.Dialogs.ShowAsyncBlockingProgressAsync(
                new GlobalProgressOptions("Syncing All Manifest Sources...", true, true, 0),
                async args =>
                {
                    var reporter = new Progress<string>(msg => args.SetText(msg));
                    result = await PlayniteLibrarySyncEngine.SyncAllAsync(
                        sources, gateway, syncGames, syncMedia, reporter, args.CancelToken);
                });

            await ReportResultAsync(progress, result, "Bulk Manifest Sync Complete");
        }

        private async Task RunSelectedGamesSyncAsync(List<Game> selectedGames, bool syncGames, bool syncMedia)
        {
            if (_api == null)
            {
                return;
            }

            var sources = ConfigManager.LoadSources();
            ConfigManager.ValidateManifests(sources);
            if (!sources.Any(s => s.IsValid))
            {
                await _api.Dialogs.ShowMessageAsync(
                    "No valid manifest sources are configured.",
                    "Manifest Sync Plugin",
                    MessageBoxButtons.OK,
                    MessageBoxSeverity.Warning,
                    Playnite.MessageBoxResult.OK);
                return;
            }

            var gateway = new PlayniteApiLibraryGateway(_api);
            SyncResult? result = null;
            string caption = selectedGames.Count == 1
                ? $"Syncing '{selectedGames[0].Name}' from Manifest..."
                : $"Syncing {selectedGames.Count} Selected Games from Manifest...";

            var progress = await _api.Dialogs.ShowAsyncBlockingProgressAsync(
                new GlobalProgressOptions(caption, true, true, 0),
                async args =>
                {
                    var reporter = new Progress<string>(msg => args.SetText(msg));
                    result = await PlayniteLibrarySyncEngine.SyncSelectedGamesAsync(
                        selectedGames, sources, gateway, syncGames, syncMedia, reporter, args.CancelToken);
                });

            await ReportResultAsync(progress, result, "Manifest Game Sync Complete");
        }

        private async Task ReportResultAsync(GlobalProgressResult progress, SyncResult? result, string title)
        {
            if (_api == null)
            {
                return;
            }

            if (progress.Error != null)
            {
                _logger?.Error(progress.Error, "Manifest sync failed.");
                await _api.Dialogs.ShowErrorMessageAsync($"Sync failed: {progress.Error.Message}", "Manifest Sync Plugin", progress.Error);
                return;
            }

            if (progress.Canceled)
            {
                return;
            }

            var text = result == null
                ? "Sync finished."
                : $"Processed: {result.Processed} | Added: {result.Added} | Updated: {result.Updated} | Skipped: {result.Skipped} | Errors: {result.Errors.Count}";

            var severity = result != null && result.Errors.Count > 0
                ? MessageBoxSeverity.Warning
                : MessageBoxSeverity.Information;

            await _api.Dialogs.ShowMessageAsync(text, title, MessageBoxButtons.OK, severity, Playnite.MessageBoxResult.OK);
        }
    }
}
