using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PlayniteManifestSyncPlugin
{
    public class SourceConfig : INotifyPropertyChanged
    {
        private string _key = string.Empty;
        private string _manifestName = string.Empty;
        private string _manifestPath = string.Empty;
        private string _platformId = string.Empty;
        private string _platformName = string.Empty;
        private string _sourceId = string.Empty;
        private string _sourceName = string.Empty;
        private bool _isValid;
        private string _validationError = string.Empty;
        private int _gameCount;
        private int _selectedSyncIndex = 2;

        public event PropertyChangedEventHandler? PropertyChanged;

        [JsonIgnore]
        public string Key
        {
            get => _key;
            set => SetField(ref _key, value);
        }

        [JsonPropertyName("manifest_name")]
        public string ManifestName
        {
            get => _manifestName;
            set => SetField(ref _manifestName, value);
        }

        [JsonPropertyName("manifest_path")]
        public string ManifestPath
        {
            get => _manifestPath;
            set => SetField(ref _manifestPath, value);
        }

        [JsonPropertyName("platform_id")]
        public string PlatformId
        {
            get => _platformId;
            set => SetField(ref _platformId, value);
        }

        [JsonPropertyName("platform_name")]
        public string PlatformName
        {
            get => _platformName;
            set => SetField(ref _platformName, value);
        }

        [JsonPropertyName("source_id")]
        public string SourceId
        {
            get => _sourceId;
            set => SetField(ref _sourceId, value);
        }

        [JsonPropertyName("source_name")]
        public string SourceName
        {
            get => _sourceName;
            set => SetField(ref _sourceName, value);
        }

        [JsonIgnore]
        public bool IsValid
        {
            get => _isValid;
            set
            {
                if (SetField(ref _isValid, value))
                {
                    OnPropertyChanged(nameof(StatusText));
                    OnPropertyChanged(nameof(CanSync));
                }
            }
        }

        [JsonIgnore]
        public string ValidationError
        {
            get => _validationError;
            set
            {
                if (SetField(ref _validationError, value))
                {
                    OnPropertyChanged(nameof(StatusText));
                }
            }
        }

        [JsonIgnore]
        public int GameCount
        {
            get => _gameCount;
            set
            {
                if (SetField(ref _gameCount, value))
                {
                    OnPropertyChanged(nameof(StatusText));
                }
            }
        }

        [JsonIgnore]
        public int SelectedSyncIndex
        {
            get => _selectedSyncIndex;
            set => SetField(ref _selectedSyncIndex, value);
        }

        [JsonIgnore]
        public string StatusText => IsValid
            ? $"Valid ({GameCount} games)"
            : (string.IsNullOrEmpty(ValidationError) ? "Not Validated" : ValidationError);

        [JsonIgnore]
        public bool CanSync => IsValid;

        [JsonIgnore]
        public string DisplayIdentity
        {
            get
            {
                var p = string.IsNullOrWhiteSpace(PlatformName) ? PlatformId : PlatformName;
                var s = string.IsNullOrWhiteSpace(SourceName) ? SourceId : SourceName;
                if (!string.IsNullOrWhiteSpace(p) && !string.IsNullOrWhiteSpace(s))
                {
                    return $"{p} | {s}";
                }
                return !string.IsNullOrWhiteSpace(p) ? p : s;
            }
        }

        private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return false;
            }
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class CustomFieldConfig
    {
        public string? name { get; set; }
        public string? value { get; set; }
    }

    public class MetadataEntry
    {
        public string? platform_id { get; set; }
        public string? platform_name { get; set; }
        public string? source_id { get; set; }
        public string? source_name { get; set; }
        public string? game_id { get; set; }
        public string? game_name { get; set; }
        public string? metadata_dir { get; set; }
        public string? metadata_source { get; set; }
        public string? metadata_id { get; set; }
        public string? title { get; set; }
        public string? release_date { get; set; }
        public string? release_type { get; set; }
        public string? description { get; set; }
        public List<string>? developers { get; set; }
        public List<string>? publishers { get; set; }
        public List<string>? regions { get; set; }
        public List<string>? genres { get; set; }
        public List<string>? play_modes { get; set; }
        public List<string>? features { get; set; }
        public List<string>? tags { get; set; }
        public int? max_players { get; set; }
        public List<string>? age_ratings { get; set; }
        public List<string>? series { get; set; }
        public int? critic_score { get; set; }
        public int? community_score { get; set; }
        public string? video_url { get; set; }
        public Dictionary<string, string>? links { get; set; }
        public Dictionary<string, string>? field_sources { get; set; }
        public string? added_at { get; set; }
        public string? updated_at { get; set; }
    }

    public class MediaEntry
    {
        public string? platform_id { get; set; }
        public string? platform_name { get; set; }
        public string? source_id { get; set; }
        public string? source_name { get; set; }
        public string? game_id { get; set; }
        public string? game_name { get; set; }
        public string? media_dir { get; set; }
        public string? media_source { get; set; }
        public string? media_id { get; set; }
        public string? manual_path { get; set; }
        public string? music_path { get; set; }
        public Dictionary<string, string>? image_paths { get; set; }
        public Dictionary<string, string>? video_paths { get; set; }
        public Dictionary<string, JsonElement>? asset_sources { get; set; }
        public string? added_at { get; set; }
        public string? updated_at { get; set; }
    }

    public class AddlAppConfig
    {
        public string? app_name { get; set; }
        public string? app_path { get; set; }
        public string? app_arguments { get; set; }
        public bool? auto_run_after { get; set; }
        public bool? auto_run_before { get; set; }
        public bool? wait_for_exit { get; set; }
        public int? priority { get; set; }
    }

    public class ManifestEntry
    {
        public string? global_id { get; set; }
        public string? platform_id { get; set; }
        public string? platform_name { get; set; }
        public string? source_id { get; set; }
        public string? source_name { get; set; }
        public string? game_id { get; set; }
        public string? game_name { get; set; }
        public string? game_folder { get; set; }
        public string? game_dir { get; set; }
        public string? game_version { get; set; }
        public string? application_path { get; set; }
        public string? application_arguments { get; set; }
        public string? config_app_path { get; set; }
        public string? config_app_arguments { get; set; }
        public bool? is_installed { get; set; }
        public bool? is_favorite { get; set; }
        public bool? is_broken { get; set; }
        public bool? is_portable { get; set; }
        public bool? is_hidden { get; set; }
        public bool? use_dosbox { get; set; }
        public string? dosbox_config_path { get; set; }
        public string? dosbox_version_path { get; set; }
        public long? install_size_bytes { get; set; }
        public string? status { get; set; }
        public string? progress { get; set; }
        public string? metadata_source { get; set; }
        public string? metadata_id { get; set; }
        public string? media_source { get; set; }
        public string? media_id { get; set; }
        public MetadataEntry? metadata { get; set; }
        public MediaEntry? media { get; set; }
        public List<CustomFieldConfig>? custom_fields { get; set; }
        public List<AddlAppConfig>? addl_apps { get; set; }
        public Dictionary<string, JsonElement>? extras { get; set; }
        public string? added_at { get; set; }
        public string? updated_at { get; set; }
    }

    public sealed class SyncResult
    {
        public int Processed { get; set; }
        public int Added { get; set; }
        public int Updated { get; set; }
        public int Skipped { get; set; }
        public List<string> Logs { get; } = new List<string>();
        public List<string> Errors { get; } = new List<string>();

        internal void Merge(SyncResult other)
        {
            Processed += other.Processed;
            Added += other.Added;
            Updated += other.Updated;
            Skipped += other.Skipped;
            Logs.AddRange(other.Logs);
            Errors.AddRange(other.Errors);
        }
    }

    internal static class SyncScopeHelper
    {
        internal static (bool syncGames, bool syncMedia, string optionText) ResolveSyncOptions(int selectedSyncIndex)
        {
            bool syncGames = selectedSyncIndex == 0 || selectedSyncIndex == 2;
            bool syncMedia = selectedSyncIndex == 1 || selectedSyncIndex == 2;
            string optionText = selectedSyncIndex switch
            {
                0 => "data",
                1 => "media",
                _ => "data and media"
            };
            return (syncGames, syncMedia, optionText);
        }
    }
}
