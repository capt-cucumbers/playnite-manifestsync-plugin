using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Playnite;

namespace PlayniteManifestSyncPlugin.Views
{
    public partial class SyncWindowView : UserControl
    {
        private readonly IPlayniteApi _api;
        private readonly string _pluginId;
        private List<SourceConfig> _sources = new List<SourceConfig>();
        private bool _isLoading;

        public SyncWindowView(IPlayniteApi api, string pluginId)
        {
            _api = api ?? throw new ArgumentNullException(nameof(api));
            _pluginId = pluginId;
            InitializeComponent();
            LoadIcons();
        }

        private async void View_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();
        }

        private void LoadIcons()
        {
            var img = IconHelper.GetBitmapIcon();
            if (img != null)
            {
                ImgHeaderIcon.Source = img;
                ImgBtnRefresh.Source = img;
            }
        }

        private async Task LoadDataAsync()
        {
            if (_isLoading)
            {
                return;
            }

            _isLoading = true;
            BtnRefresh.IsEnabled = false;
            TxtStatus.Text = "Loading manifest sources...";

            try
            {
                _sources = await Task.Run(() =>
                {
                    var loaded = ConfigManager.LoadSources();
                    ConfigManager.ValidateManifests(loaded);
                    return loaded;
                });

                LstSources.ItemsSource = _sources;
                TxtEmpty.Visibility = _sources.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                int validCount = _sources.Count(s => s.IsValid);
                TxtStatus.Text = _sources.Count == 0
                    ? "No sources configured."
                    : $"{validCount}/{_sources.Count} manifest sources ready.";
            }
            catch (Exception ex)
            {
                TxtStatus.Text = $"Failed to load manifests: {ex.Message}";
            }
            finally
            {
                BtnRefresh.IsEnabled = true;
                _isLoading = false;
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();
        }

        private async void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                bool saved = await _api.MainView.OpenPluginSettingsAsync(_pluginId);
                if (saved)
                {
                    await LoadDataAsync();
                }
            }
            catch (Exception ex)
            {
                await _api.Dialogs.ShowErrorMessageAsync($"Failed to open settings: {ex.Message}", "Manifest Sync Plugin", ex);
            }
        }

        private async void BtnRowSync_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.DataContext is not SourceConfig source)
            {
                return;
            }

            var (syncGames, syncMedia, optionText) = SyncScopeHelper.ResolveSyncOptions(source.SelectedSyncIndex);
            var gateway = new PlayniteApiLibraryGateway(_api);
            SyncResult? syncResult = null;

            var progressResult = await _api.Dialogs.ShowAsyncBlockingProgressAsync(
                new GlobalProgressOptions($"Syncing {source.ManifestName}...", true, false, 0),
                async args =>
                {
                    var progress = new Progress<string>(msg => args.SetText(msg));
                    syncResult = await PlayniteLibrarySyncEngine.SyncSourceAsync(
                        source, gateway, syncGames, syncMedia, progress, args.CancelToken);
                });

            await HandleSyncOutcomeAsync(
                progressResult,
                syncResult,
                $"Successfully synced {optionText} for '{source.ManifestName}'.");
        }

        private async void BtnSyncAll_Click(object sender, RoutedEventArgs e)
        {
            if (_sources.Count == 0)
            {
                await _api.Dialogs.ShowMessageAsync(
                    "No manifest sources are configured.",
                    "Manifest Sync Plugin",
                    MessageBoxButtons.OK,
                    MessageBoxSeverity.Information,
                    Playnite.MessageBoxResult.OK);
                return;
            }

            var (syncGames, syncMedia, optionText) = SyncScopeHelper.ResolveSyncOptions(CmbBulkSyncScope.SelectedIndex);
            var gateway = new PlayniteApiLibraryGateway(_api);
            SyncResult? syncResult = null;

            var progressResult = await _api.Dialogs.ShowAsyncBlockingProgressAsync(
                new GlobalProgressOptions("Syncing All Manifest Sources...", true, true, 0),
                async args =>
                {
                    var progress = new Progress<string>(msg => args.SetText(msg));
                    syncResult = await PlayniteLibrarySyncEngine.SyncAllAsync(
                        _sources, gateway, syncGames, syncMedia, progress, args.CancelToken);
                });

            await HandleSyncOutcomeAsync(
                progressResult,
                syncResult,
                $"Successfully synced {optionText} across configured sources.");
        }

        private async Task HandleSyncOutcomeAsync(
            GlobalProgressResult progressResult,
            SyncResult? result,
            string headline)
        {
            if (progressResult.Error != null)
            {
                await _api.Dialogs.ShowErrorMessageAsync(
                    $"Sync failed: {progressResult.Error.Message}",
                    "Manifest Sync Plugin",
                    progressResult.Error);
                return;
            }

            if (progressResult.Canceled)
            {
                await _api.Dialogs.ShowMessageAsync(
                    "Sync was cancelled.",
                    "Manifest Sync Plugin",
                    MessageBoxButtons.OK,
                    MessageBoxSeverity.Warning,
                    Playnite.MessageBoxResult.OK);
                return;
            }

            var summary = result == null
                ? headline
                : $"{headline}\n\nProcessed: {result.Processed} | Added: {result.Added} | Updated: {result.Updated} | Skipped: {result.Skipped} | Errors: {result.Errors.Count}";

            var severity = result != null && result.Errors.Count > 0
                ? MessageBoxSeverity.Warning
                : MessageBoxSeverity.Information;

            await _api.Dialogs.ShowMessageAsync(summary, "Sync Complete", MessageBoxButtons.OK, severity, Playnite.MessageBoxResult.OK);
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            Window.GetWindow(this)?.Close();
        }
    }
}
