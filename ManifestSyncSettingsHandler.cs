using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Playnite;
using PlayniteManifestSyncPlugin.Views;

namespace PlayniteManifestSyncPlugin
{
    public sealed class ManifestSyncSettingsHandler : PluginSettingsHandler
    {
        private readonly IPlayniteApi _api;
        private ObservableCollection<SourceConfig> _editingSources = new ObservableCollection<SourceConfig>();
        private SettingsView? _view;

        public ManifestSyncSettingsHandler(IPlayniteApi api)
        {
            _api = api ?? throw new ArgumentNullException(nameof(api));
        }

        public override Task BeginEditAsync(BeginEditArgs args)
        {
            var loaded = ConfigManager.LoadSources();
            _editingSources = new ObservableCollection<SourceConfig>(loaded.Select(s => new SourceConfig
            {
                Key = s.Key,
                ManifestName = s.ManifestName,
                ManifestPath = s.ManifestPath,
                PlatformId = s.PlatformId,
                PlatformName = s.PlatformName,
                SourceId = s.SourceId,
                SourceName = s.SourceName
            }));
            return Task.CompletedTask;
        }

        public override FrameworkElement GetEditView(GetSettingsViewArgs args)
        {
            _view = new SettingsView(_api, _editingSources);
            return _view;
        }

        public override Task<ICollection<string>> VerifySettingsAsync(VerifySettingsArgs args)
        {
            var errors = new List<string>();
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var source in _editingSources)
            {
                var key = (source.Key ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(key))
                {
                    errors.Add("Every manifest source must have a non-empty Key / ID.");
                }
                else if (!seenKeys.Add(key))
                {
                    errors.Add($"Duplicate manifest source Key '{key}'.");
                }

                if (string.IsNullOrWhiteSpace(source.ManifestName))
                {
                    errors.Add($"Source '{key}' must have a Display Name.");
                }
                if (string.IsNullOrWhiteSpace(source.ManifestPath))
                {
                    errors.Add($"Source '{key}' must specify a Manifest File path.");
                }
            }

            return Task.FromResult<ICollection<string>>(errors);
        }

        public override Task EndEditAsync(EndEditArgs args)
        {
            ConfigManager.SaveSources(_editingSources);
            return Task.CompletedTask;
        }

        public override Task CancelEditAsync(CancelEditArgs args)
        {
            _editingSources.Clear();
            return Task.CompletedTask;
        }

        public override ValueTask DisposeAsync()
        {
            _view = null;
            return ValueTask.CompletedTask;
        }
    }
}
