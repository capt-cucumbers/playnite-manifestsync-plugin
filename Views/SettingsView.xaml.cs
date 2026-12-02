using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Playnite;

namespace PlayniteManifestSyncPlugin.Views
{
    public partial class SettingsView : UserControl
    {
        private readonly IPlayniteApi _api;

        public ObservableCollection<SourceConfig> EditingSources { get; }

        public SettingsView(IPlayniteApi api, ObservableCollection<SourceConfig> editingSources)
        {
            _api = api ?? throw new ArgumentNullException(nameof(api));
            EditingSources = editingSources ?? throw new ArgumentNullException(nameof(editingSources));
            InitializeComponent();
            LstEditSources.ItemsSource = EditingSources;
        }

        private void BtnAddSource_Click(object sender, RoutedEventArgs e)
        {
            EditingSources.Add(new SourceConfig
            {
                Key = $"windows_source_{EditingSources.Count + 1}",
                ManifestName = "New Manifest Source",
                PlatformId = "windows",
                PlatformName = "PC (Windows)",
                SourceId = "local",
                SourceName = "Local"
            });
        }

        private void BtnRemoveSource_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is SourceConfig source)
            {
                EditingSources.Remove(source);
            }
        }

        private async void BtnBrowseManifest_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.DataContext is not SourceConfig source)
            {
                return;
            }

            try
            {
                var initialDir = !string.IsNullOrWhiteSpace(source.ManifestPath)
                    ? Path.GetDirectoryName(source.ManifestPath) ?? string.Empty
                    : string.Empty;

                var filters = new Dictionary<string, string[]>
                {
                    ["Manifest JSON"] = new[] { "*.json" }
                };

                var selected = await _api.Dialogs.SelectFileAsync(filters, allowMultiple: false, initialDir);
                if (selected != null && selected.Count > 0 && !string.IsNullOrWhiteSpace(selected[0]))
                {
                    source.ManifestPath = selected[0];
                }
            }
            catch (Exception ex)
            {
                await _api.Dialogs.ShowErrorMessageAsync($"Failed to browse file: {ex.Message}", "Manifest Sync Settings", ex);
            }
        }
    }
}
