using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows.Media.Imaging;
using Playnite;

namespace PlayniteManifestSyncPlugin
{
    public static class ConfigManager
    {
        private static readonly object SyncLock = new object();
        private static string? _pluginInstallDir;

        public static string PluginInstallDir
        {
            get
            {
                lock (SyncLock)
                {
                    if (!string.IsNullOrWhiteSpace(_pluginInstallDir))
                    {
                        return _pluginInstallDir;
                    }
                }
                return Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)
                    ?? AppDomain.CurrentDomain.BaseDirectory;
            }
        }

        public static string ConfigFilePath => Path.Combine(PluginInstallDir, "config.json");

        public static void Initialize(string? pluginInstallDir)
        {
            if (string.IsNullOrWhiteSpace(pluginInstallDir))
            {
                return;
            }

            lock (SyncLock)
            {
                _pluginInstallDir = pluginInstallDir;
            }

            EnsureConfigExists();
        }

        internal static void EnsureConfigExists()
        {
            try
            {
                var configPath = ConfigFilePath;
                if (File.Exists(configPath))
                {
                    return;
                }

                var distPath = Path.Combine(PluginInstallDir, "config.dist.json");
                if (File.Exists(distPath))
                {
                    File.Copy(distPath, configPath, overwrite: false);
                }
            }
            catch
            {
                // Ignore auto-copy failures in restricted test environments
            }
        }

        public static List<SourceConfig> LoadSources()
        {
            return LoadSources(ConfigFilePath);
        }

        public static List<SourceConfig> LoadSources(string configPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(configPath) || !File.Exists(configPath))
                {
                    return new List<SourceConfig>();
                }

                var json = File.ReadAllText(configPath);
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var dict = JsonSerializer.Deserialize<Dictionary<string, SourceConfig>>(json, options);
                if (dict == null)
                {
                    return new List<SourceConfig>();
                }

                var sources = new List<SourceConfig>(dict.Count);
                foreach (var kvp in dict)
                {
                    kvp.Value.Key = kvp.Key;
                    sources.Add(kvp.Value);
                }
                return sources;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to load config.json: {ex.Message}");
                return new List<SourceConfig>();
            }
        }

        public static void SaveSources(IEnumerable<SourceConfig> sources)
        {
            SaveSources(ConfigFilePath, sources);
        }

        public static void SaveSources(string configPath, IEnumerable<SourceConfig> sources)
        {
            var dict = new Dictionary<string, SourceConfig>(StringComparer.OrdinalIgnoreCase);
            int fallbackIdx = 1;
            foreach (var source in sources)
            {
                var key = !string.IsNullOrWhiteSpace(source.Key)
                    ? source.Key.Trim()
                    : BuildDefaultKey(source, fallbackIdx++);
                source.Key = key;
                dict[key] = source;
            }

            var dir = Path.GetDirectoryName(configPath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var options = new JsonSerializerOptions { WriteIndented = true };
            var json = JsonSerializer.Serialize(dict, options);
            File.WriteAllText(configPath, json);
        }

        private static string BuildDefaultKey(SourceConfig source, int fallbackIdx)
        {
            var p = (source.PlatformId ?? string.Empty).Trim().ToLowerInvariant();
            var s = (source.SourceId ?? string.Empty).Trim().ToLowerInvariant();
            if (!string.IsNullOrEmpty(p) && !string.IsNullOrEmpty(s))
            {
                return $"{p}_{s}";
            }
            if (!string.IsNullOrEmpty(s))
            {
                return s;
            }
            return $"source_{fallbackIdx}";
        }

        public static void ValidateManifests(IEnumerable<SourceConfig> sources)
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

            foreach (var source in sources)
            {
                bool valid = false;
                int count = 0;
                string validationError = string.Empty;

                try
                {
                    if (string.IsNullOrWhiteSpace(source.ManifestPath))
                    {
                        validationError = "Manifest path is not configured.";
                    }
                    else if (!File.Exists(source.ManifestPath))
                    {
                        validationError = "Manifest file not found";
                    }
                    else
                    {
                        var json = File.ReadAllText(source.ManifestPath);
                        var manifest = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json, options);
                        if (manifest != null)
                        {
                            valid = true;
                            count = manifest.Count;
                        }
                        else
                        {
                            validationError = "Manifest JSON is empty or invalid.";
                        }
                    }
                }
                catch (Exception ex)
                {
                    validationError = $"Validation failed: {ex.Message}";
                }

                source.IsValid = valid;
                source.GameCount = count;
                source.ValidationError = validationError;
            }
        }
    }

    public static class IconHelper
    {
        private static BitmapImage? _cachedBitmapIcon;

        public static string GetIconPath()
        {
            return Path.Combine(ConfigManager.PluginInstallDir, "resources", "GameSyncIcon.png");
        }

        public static UIIcon? GetUiIcon()
        {
            try
            {
                var path = GetIconPath();
                if (File.Exists(path))
                {
                    return UIIcon.FromBitmapFile(path);
                }
            }
            catch
            {
                // Ignore missing icon in test environments
            }
            return null;
        }

        public static BitmapImage? GetBitmapIcon()
        {
            if (_cachedBitmapIcon != null)
            {
                return _cachedBitmapIcon;
            }

            try
            {
                var iconPath = GetIconPath();
                if (File.Exists(iconPath))
                {
                    var bytes = File.ReadAllBytes(iconPath);
                    using var stream = new MemoryStream(bytes);
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = stream;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    _cachedBitmapIcon = bitmap;
                }
            }
            catch
            {
                // Ignore
            }
            return _cachedBitmapIcon;
        }
    }
}
