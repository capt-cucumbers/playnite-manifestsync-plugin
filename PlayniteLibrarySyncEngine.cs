using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ByteAether.Ulid;
using Playnite;

namespace PlayniteManifestSyncPlugin
{
    public interface IPlayniteLibraryGateway
    {
        IReadOnlyList<Game> GetGames();
        IReadOnlyList<Platform> GetPlatforms();
        IReadOnlyList<PlatformDefinition> GetPlatformDefinitions();
        IReadOnlyList<Source> GetSources();
        IReadOnlyList<Company> GetCompanies();
        IReadOnlyList<Genre> GetGenres();
        IReadOnlyList<Feature> GetFeatures();
        IReadOnlyList<Tag> GetTags();
        IReadOnlyList<Series> GetSeries();
        IReadOnlyList<AgeRating> GetAgeRatings();
        IReadOnlyList<Region> GetRegions();
        IReadOnlyList<RegionDefinition> GetRegionDefinitions();
        IReadOnlyList<CompletionStatus> GetCompletionStatuses();
        IReadOnlyList<ExternalIdentifierType> GetExternalIdentifierTypes();
        IReadOnlyList<WebLinkType> GetWebLinkTypes();
        GameDescription? GetGameDescription(string gameId);
        GameAction? GetGameAction(string actionId);

        Task AddGameAsync(Game game);
        Task UpdateGameAsync(Game game);
        Task AddPlatformAsync(Platform platform);
        Task AddSourceAsync(Source source);
        Task AddCompanyAsync(Company company);
        Task AddGenreAsync(Genre genre);
        Task AddFeatureAsync(Feature feature);
        Task AddTagAsync(Tag tag);
        Task AddSeriesAsync(Series series);
        Task AddAgeRatingAsync(AgeRating ageRating);
        Task AddRegionAsync(Region region);
        Task AddCompletionStatusAsync(CompletionStatus status);
        Task AddExternalIdentifierTypeAsync(ExternalIdentifierType idType);
        Task AddWebLinkTypeAsync(WebLinkType linkType);
        Task SaveGameDescriptionAsync(GameDescription description, bool isNew);
        Task SaveGameActionAsync(GameAction action, bool isNew);
        Task RemoveGameActionAsync(string actionId);
        Task<string?> AddMediaFileAsync(string sourceFilePath, string ownerGameId, string targetFileName);
        void RemoveMediaFile(string databasePath);
    }

    public sealed class PlayniteApiLibraryGateway : IPlayniteLibraryGateway
    {
        private readonly IPlayniteApi _api;

        public PlayniteApiLibraryGateway(IPlayniteApi api)
        {
            _api = api ?? throw new ArgumentNullException(nameof(api));
        }

        public IReadOnlyList<Game> GetGames() => _api.Library.Games.ToList();
        public IReadOnlyList<Platform> GetPlatforms() => _api.Library.Platforms.ToList();
        public IReadOnlyList<PlatformDefinition> GetPlatformDefinitions() => _api.GetPlatforms();
        public IReadOnlyList<Source> GetSources() => _api.Library.Sources.ToList();
        public IReadOnlyList<Company> GetCompanies() => _api.Library.Companies.ToList();
        public IReadOnlyList<Genre> GetGenres() => _api.Library.Genres.ToList();
        public IReadOnlyList<Feature> GetFeatures() => _api.Library.Features.ToList();
        public IReadOnlyList<Tag> GetTags() => _api.Library.Tags.ToList();
        public IReadOnlyList<Series> GetSeries() => _api.Library.Series.ToList();
        public IReadOnlyList<AgeRating> GetAgeRatings() => _api.Library.AgeRatings.ToList();
        public IReadOnlyList<Region> GetRegions() => _api.Library.Regions.ToList();
        public IReadOnlyList<RegionDefinition> GetRegionDefinitions() => _api.GetRegions();
        public IReadOnlyList<CompletionStatus> GetCompletionStatuses() => _api.Library.CompletionStatuses.ToList();
        public IReadOnlyList<ExternalIdentifierType> GetExternalIdentifierTypes() => _api.Library.ExternalIdentifierTypes.ToList();
        public IReadOnlyList<WebLinkType> GetWebLinkTypes() => _api.Library.WebLinkTypes.ToList();
        public GameDescription? GetGameDescription(string gameId) => _api.Library.GameDescriptions.Get(gameId);
        public GameAction? GetGameAction(string actionId) => _api.Library.GameActions.Get(actionId);

        public Task AddGameAsync(Game game) => _api.Library.Games.AddAsync(game);
        public Task UpdateGameAsync(Game game) => _api.Library.Games.UpdateAsync(game);
        public Task AddPlatformAsync(Platform platform) => _api.Library.Platforms.AddAsync(platform);
        public Task AddSourceAsync(Source source) => _api.Library.Sources.AddAsync(source);
        public Task AddCompanyAsync(Company company) => _api.Library.Companies.AddAsync(company);
        public Task AddGenreAsync(Genre genre) => _api.Library.Genres.AddAsync(genre);
        public Task AddFeatureAsync(Feature feature) => _api.Library.Features.AddAsync(feature);
        public Task AddTagAsync(Tag tag) => _api.Library.Tags.AddAsync(tag);
        public Task AddSeriesAsync(Series series) => _api.Library.Series.AddAsync(series);
        public Task AddAgeRatingAsync(AgeRating ageRating) => _api.Library.AgeRatings.AddAsync(ageRating);
        public Task AddRegionAsync(Region region) => _api.Library.Regions.AddAsync(region);
        public Task AddCompletionStatusAsync(CompletionStatus status) => _api.Library.CompletionStatuses.AddAsync(status);
        public Task AddExternalIdentifierTypeAsync(ExternalIdentifierType idType) => _api.Library.ExternalIdentifierTypes.AddAsync(idType);
        public Task AddWebLinkTypeAsync(WebLinkType linkType) => _api.Library.WebLinkTypes.AddAsync(linkType);

        public Task SaveGameDescriptionAsync(GameDescription description, bool isNew) =>
            isNew ? _api.Library.GameDescriptions.AddAsync(description) : _api.Library.GameDescriptions.UpdateAsync(description);

        public Task SaveGameActionAsync(GameAction action, bool isNew) =>
            isNew ? _api.Library.GameActions.AddAsync(action) : _api.Library.GameActions.UpdateAsync(action);

        public Task RemoveGameActionAsync(string actionId) => _api.Library.GameActions.RemoveAsync(actionId);

        public async Task<string?> AddMediaFileAsync(string sourceFilePath, string ownerGameId, string targetFileName)
        {
            return await _api.Library.AddFileAsync(sourceFilePath, ownerGameId, targetFileName, useAddonFolder: false);
        }

        public void RemoveMediaFile(string databasePath)
        {
            if (!string.IsNullOrWhiteSpace(databasePath))
            {
                _api.Library.RemoveFile(databasePath);
            }
        }
    }

    public static class PlayniteLibrarySyncEngine
    {
        internal const string ExtIdGlobal = "gamebox.global";
        internal const string ExtIdSource = "gamebox.source";
        internal const string ExtIdGame = "gamebox.game";
        internal const string ExtIdPlatform = "gamebox.platform";
        internal const string ExtIdMetadata = "gamebox.metadata";
        internal const string ExtIdMedia = "gamebox.media";

        private static readonly SemaphoreSlim SyncGate = new SemaphoreSlim(1, 1);
        private static readonly Regex HtmlTagRegex = new Regex(@"<\s*[a-zA-Z][^>]*>", RegexOptions.Compiled);

        public static bool IsSyncBusy => SyncGate.CurrentCount == 0;

        private static readonly Dictionary<string, string> SourceDisplayNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "amazon", "Amazon Games" },
            { "depot", "Depot" },
            { "epic", "Epic Games" },
            { "gog", "GOG.com" },
            { "gog_games", "GOG-games.to" },
            { "grabbed", "Grabbed" },
            { "local", "Local" },
            { "steam", "Steam" },
            { "xbox", "Xbox" },
            { "exodos", "eXoDOS" },
            { "exowin3x", "eXoWin3x" },
            { "exowin9x", "eXoWin9x" },
            { "exoappleiigs", "eXoAppleIIGS" },
            { "exoscummvm", "eXoScummVM" },
            { "exodreamm", "eXoDREAMM" }
        };

        private static readonly Dictionary<string, string> PlatformDisplayNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "windows", "PC (Windows)" },
            { "pc_windows", "PC (Windows)" },
            { "ms-dos", "PC (DOS)" },
            { "pc_dos", "PC (DOS)" },
            { "apple_iigs", "Apple IIGS" },
            { "scummvm", "ScummVM" }
        };

        private static readonly Dictionary<string, string> PlatformSpecAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "windows", "pc_windows" },
            { "pc (windows)", "pc_windows" },
            { "pc_windows", "pc_windows" },
            { "ms-dos", "pc_dos" },
            { "dos", "pc_dos" },
            { "pc (dos)", "pc_dos" },
            { "pc_dos", "pc_dos" },
            { "linux", "pc_linux" },
            { "pc (linux)", "pc_linux" },
            { "pc_linux", "pc_linux" },
            { "macos", "macintosh" },
            { "mac", "macintosh" },
            { "xbox", "xbox" },
            { "xbox 360", "xbox360" },
            { "xbox one", "xbox_one" },
            { "xbox series", "xbox_series" }
        };

        private static readonly Dictionary<string, string> WebLinkTypeAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "official", "official.website" },
            { "official.website", "official.website" },
            { "website", "official.website" },
            { "homepage", "official.website" },
            { "steam", "steam" },
            { "steam.forums", "steam.forums" },
            { "wikipedia", "wikipedia" },
            { "youtube", "youtube" },
            { "trailer", "youtube" },
            { "gog", "gog" },
            { "epic", "epic" },
            { "discord", "discord" },
            { "reddit", "subreddit" },
            { "subreddit", "subreddit" },
            { "twitter", "twitter" },
            { "x", "twitter" },
            { "facebook", "facebook" },
            { "instagram", "instagram" },
            { "twitch", "twitch" },
            { "bluesky", "bluesky" },
            { "wiki", "community.wiki" },
            { "community.wiki", "community.wiki" },
            { "xbox", "xbox" },
            { "playstation", "playstation" },
            { "nintendo", "nintendo" }
        };

        private sealed class SyncLookupCache
        {
            public Dictionary<string, Source> SourcesByName { get; } = new Dictionary<string, Source>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, Platform> PlatformsByName { get; } = new Dictionary<string, Platform>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, Platform> PlatformsBySpec { get; } = new Dictionary<string, Platform>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, Company> CompaniesByName { get; } = new Dictionary<string, Company>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, Genre> GenresByName { get; } = new Dictionary<string, Genre>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, Feature> FeaturesByName { get; } = new Dictionary<string, Feature>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, Tag> TagsByName { get; } = new Dictionary<string, Tag>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, Series> SeriesByName { get; } = new Dictionary<string, Series>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, AgeRating> AgeRatingsByName { get; } = new Dictionary<string, AgeRating>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, Region> RegionsByName { get; } = new Dictionary<string, Region>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, CompletionStatus> StatusesByName { get; } = new Dictionary<string, CompletionStatus>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, ExternalIdentifierType> ExtIdTypesById { get; } = new Dictionary<string, ExternalIdentifierType>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, WebLinkType> WebLinkTypesById { get; } = new Dictionary<string, WebLinkType>(StringComparer.OrdinalIgnoreCase);
            public IReadOnlyList<PlatformDefinition> PlatformDefs { get; set; } = Array.Empty<PlatformDefinition>();
            public IReadOnlyList<RegionDefinition> RegionDefs { get; set; } = Array.Empty<RegionDefinition>();
        }

        internal static async Task<T> RunExclusiveAsync<T>(Func<Task<T>> action, CancellationToken token = default)
        {
            await SyncGate.WaitAsync(token);
            try
            {
                return await action();
            }
            finally
            {
                SyncGate.Release();
            }
        }

        internal static string ResolveSourceName(ManifestEntry entry, SourceConfig? sourceConfig = null)
        {
            if (!string.IsNullOrWhiteSpace(entry.source_name))
                return entry.source_name.Trim();
            if (!string.IsNullOrWhiteSpace(sourceConfig?.SourceName))
                return sourceConfig.SourceName.Trim();
            if (!string.IsNullOrWhiteSpace(entry.source_id))
            {
                var key = entry.source_id.Trim();
                return SourceDisplayNames.TryGetValue(key, out var display) ? display : key;
            }
            if (!string.IsNullOrWhiteSpace(sourceConfig?.SourceId))
            {
                var key = sourceConfig.SourceId.Trim();
                return SourceDisplayNames.TryGetValue(key, out var display) ? display : key;
            }
            return string.Empty;
        }

        internal static string ResolvePlatformName(ManifestEntry entry, SourceConfig? sourceConfig = null)
        {
            if (!string.IsNullOrWhiteSpace(entry.platform_name))
                return entry.platform_name.Trim();
            if (!string.IsNullOrWhiteSpace(sourceConfig?.PlatformName))
                return sourceConfig.PlatformName.Trim();
            if (!string.IsNullOrWhiteSpace(entry.platform_id))
            {
                var key = entry.platform_id.Trim();
                return PlatformDisplayNames.TryGetValue(key, out var display) ? display : key;
            }
            if (!string.IsNullOrWhiteSpace(sourceConfig?.PlatformId))
            {
                var key = sourceConfig.PlatformId.Trim();
                return PlatformDisplayNames.TryGetValue(key, out var display) ? display : key;
            }
            return string.Empty;
        }

        internal static string ResolveSourceId(ManifestEntry entry, SourceConfig? sourceConfig = null)
        {
            if (!string.IsNullOrWhiteSpace(entry.source_id))
                return entry.source_id.Trim();
            if (!string.IsNullOrWhiteSpace(sourceConfig?.SourceId))
                return sourceConfig.SourceId.Trim();
            return string.Empty;
        }

        internal static string ResolvePlatformId(ManifestEntry entry, SourceConfig? sourceConfig = null)
        {
            if (!string.IsNullOrWhiteSpace(entry.platform_id))
                return entry.platform_id.Trim();
            if (!string.IsNullOrWhiteSpace(sourceConfig?.PlatformId))
                return sourceConfig.PlatformId.Trim();
            return string.Empty;
        }

        internal static Dictionary<string, ManifestEntry> LoadManifest(string path)
        {
            var json = File.ReadAllText(path);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            return JsonSerializer.Deserialize<Dictionary<string, ManifestEntry>>(json, options)
                ?? new Dictionary<string, ManifestEntry>();
        }

        public static async Task<SyncResult> SyncAllAsync(
            List<SourceConfig> sources,
            IPlayniteLibraryGateway library,
            bool syncGames = true,
            bool syncMedia = true,
            IProgress<string>? progress = null,
            CancellationToken token = default)
        {
            return await RunExclusiveAsync(async () =>
            {
                var aggregate = new SyncResult();
                var cache = BuildLookupCache(library);
                await EnsureGameBoxExternalIdTypesAsync(library, cache);

                var validSources = sources.Where(s => s.IsValid && File.Exists(s.ManifestPath)).ToList();
                if (validSources.Count == 0)
                {
                    return aggregate;
                }

                foreach (var source in validSources)
                {
                    token.ThrowIfCancellationRequested();
                    progress?.Report($"Syncing {source.ManifestName}...");
                    var sub = await SyncSourceCoreAsync(source, library, cache, syncGames, syncMedia, progress, token);
                    aggregate.Merge(sub);
                }

                return aggregate;
            }, token);
        }

        public static async Task<SyncResult> SyncSourceAsync(
            SourceConfig source,
            IPlayniteLibraryGateway library,
            bool syncGames = true,
            bool syncMedia = true,
            IProgress<string>? progress = null,
            CancellationToken token = default)
        {
            return await RunExclusiveAsync(async () =>
            {
                var cache = BuildLookupCache(library);
                await EnsureGameBoxExternalIdTypesAsync(library, cache);
                return await SyncSourceCoreAsync(source, library, cache, syncGames, syncMedia, progress, token);
            }, token);
        }

        public static async Task<SyncResult> SyncEntriesAsync(
            Dictionary<string, ManifestEntry> entries,
            SourceConfig? sourceConfig,
            IPlayniteLibraryGateway library,
            bool syncGames = true,
            bool syncMedia = true,
            IProgress<string>? progress = null,
            CancellationToken token = default)
        {
            return await RunExclusiveAsync(async () =>
            {
                var cache = BuildLookupCache(library);
                await EnsureGameBoxExternalIdTypesAsync(library, cache);
                return await SyncEntriesCoreAsync(entries, sourceConfig, library, cache, syncGames, syncMedia, progress, token);
            }, token);
        }

        public static async Task<SyncResult> ApplyDirectEntryAsync(
            ManifestEntry entry,
            SourceConfig? sourceConfig,
            IPlayniteLibraryGateway library,
            bool syncGames = true,
            bool syncMedia = true,
            CancellationToken token = default)
        {
            var gameId = entry.game_id ?? string.Empty;
            var entries = new Dictionary<string, ManifestEntry>
            {
                [gameId] = entry
            };
            return await SyncEntriesAsync(entries, sourceConfig, library, syncGames, syncMedia, null, token);
        }

        public static async Task<SyncResult> SyncSelectedGamesAsync(
            IReadOnlyList<Game> selectedGames,
            List<SourceConfig> sources,
            IPlayniteLibraryGateway library,
            bool syncGames = true,
            bool syncMedia = true,
            IProgress<string>? progress = null,
            CancellationToken token = default)
        {
            return await RunExclusiveAsync(async () =>
            {
                var result = new SyncResult();
                if (selectedGames == null || selectedGames.Count == 0)
                {
                    return result;
                }

                var validSources = sources.Where(s => s.IsValid && File.Exists(s.ManifestPath)).ToList();
                if (validSources.Count == 0)
                {
                    return result;
                }

                var cache = BuildLookupCache(library);
                await EnsureGameBoxExternalIdTypesAsync(library, cache);
                var sourceNamesById = cache.SourcesByName.Values.ToDictionary(s => s.Id, s => s.Name, StringComparer.OrdinalIgnoreCase);
                var platformsById = cache.PlatformsByName.Values.ToDictionary(p => p.Id, p => p, StringComparer.OrdinalIgnoreCase);

                var loadedManifests = new Dictionary<string, Dictionary<string, ManifestEntry>>(StringComparer.OrdinalIgnoreCase);
                foreach (var src in validSources)
                {
                    loadedManifests[src.Key] = LoadManifest(src.ManifestPath);
                }

                int total = selectedGames.Count;
                for (int i = 0; i < total; i++)
                {
                    token.ThrowIfCancellationRequested();
                    var selected = selectedGames[i];
                    progress?.Report($"[{i + 1}/{total}] Finding manifest for {selected.Name}...");

                    (SourceConfig Source, string GameId, ManifestEntry Entry)? match = FindManifestMatchForGame(
                        selected, validSources, loadedManifests, sourceNamesById, platformsById, cache);

                    if (match == null)
                    {
                        result.Skipped++;
                        result.Logs.Add($"No matching manifest entry found for '{selected.Name}'.");
                        continue;
                    }

                    var matched = match.Value;
                    var subset = new Dictionary<string, ManifestEntry> { [matched.GameId] = matched.Entry };
                    var sub = await SyncEntriesCoreAsync(subset, matched.Source, library, cache, syncGames, syncMedia, null, token);
                    result.Merge(sub);
                }

                return result;
            }, token);
        }

        private static (SourceConfig Source, string GameId, ManifestEntry Entry)? FindManifestMatchForGame(
            Game selected,
            List<SourceConfig> validSources,
            Dictionary<string, Dictionary<string, ManifestEntry>> loadedManifests,
            Dictionary<string, string> sourceNamesById,
            Dictionary<string, Platform> platformsById,
            SyncLookupCache cache)
        {
            var singleTargetList = new List<Game> { selected };
            var extSourceId = GetExternalId(selected, ExtIdSource);
            var extGameId = GetExternalId(selected, ExtIdGame);

            // Prefer matching SourceConfig first if gamebox.source or Playnite Source narrows it
            var orderedSources = validSources
                .OrderByDescending(s =>
                    (!string.IsNullOrEmpty(extSourceId) && string.Equals(s.SourceId, extSourceId, StringComparison.OrdinalIgnoreCase)) ||
                    GameMatchesSource(selected, s.SourceId, s.SourceName, sourceNamesById))
                .ToList();

            foreach (var src in orderedSources)
            {
                if (!loadedManifests.TryGetValue(src.Key, out var manifest) || manifest.Count == 0)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(extGameId) && manifest.TryGetValue(extGameId, out var directByKey))
                {
                    return (src, extGameId, directByKey);
                }

                foreach (var kvp in manifest)
                {
                    var keyGameId = string.IsNullOrWhiteSpace(kvp.Value.game_id) ? kvp.Key : kvp.Value.game_id!;
                    if (MatchGame(keyGameId, kvp.Value, src, singleTargetList, sourceNamesById, platformsById) != null)
                    {
                        return (src, keyGameId, kvp.Value);
                    }
                }
            }

            return null;
        }

        internal static string GetExternalId(Game game, string typeId)
        {
            return game.ExternalIdentifiers?.FirstOrDefault(e =>
                string.Equals(e.TypeId, typeId, StringComparison.OrdinalIgnoreCase))?.IdValue ?? string.Empty;
        }

        private static async Task<SyncResult> SyncSourceCoreAsync(
            SourceConfig source,
            IPlayniteLibraryGateway library,
            SyncLookupCache cache,
            bool syncGames,
            bool syncMedia,
            IProgress<string>? progress,
            CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(source.ManifestPath) || !File.Exists(source.ManifestPath))
            {
                throw new FileNotFoundException($"Manifest file not found: {source.ManifestPath}");
            }

            var manifest = LoadManifest(source.ManifestPath);
            return await SyncEntriesCoreAsync(manifest, source, library, cache, syncGames, syncMedia, progress, token);
        }

        private static async Task<SyncResult> SyncEntriesCoreAsync(
            Dictionary<string, ManifestEntry> manifest,
            SourceConfig? sourceConfig,
            IPlayniteLibraryGateway library,
            SyncLookupCache cache,
            bool syncGames,
            bool syncMedia,
            IProgress<string>? progress,
            CancellationToken token)
        {
            var result = new SyncResult();
            if (manifest.Count == 0)
            {
                return result;
            }

            var allGames = library.GetGames().ToList();
            var sourceNamesById = cache.SourcesByName.Values.ToDictionary(s => s.Id, s => s.Name, StringComparer.OrdinalIgnoreCase);
            var platformsById = cache.PlatformsByName.Values.ToDictionary(p => p.Id, p => p, StringComparer.OrdinalIgnoreCase);

            int current = 0;
            int total = manifest.Count;

            foreach (var kvp in manifest)
            {
                token.ThrowIfCancellationRequested();
                current++;

                var entry = kvp.Value;
                var gameId = string.IsNullOrWhiteSpace(entry.game_id) ? kvp.Key : entry.game_id!;
                var displayTitle = !string.IsNullOrWhiteSpace(entry.metadata?.title)
                    ? entry.metadata.title!
                    : (!string.IsNullOrWhiteSpace(entry.game_name) ? entry.game_name! : gameId);

                if (progress != null && (current % 5 == 1 || current == total))
                {
                    progress.Report($"[{current}/{total}] Syncing {displayTitle}...");
                }

                try
                {
                    var matchedGame = MatchGame(gameId, entry, sourceConfig, allGames, sourceNamesById, platformsById);

                    if (!syncGames)
                    {
                        if (matchedGame == null)
                        {
                            result.Skipped++;
                            continue;
                        }

                        if (syncMedia)
                        {
                            bool mediaChanged = await ApplyMediaAsync(matchedGame, entry, library);
                            await UpsertGameBoxIdentifiersAsync(matchedGame, gameId, entry, sourceConfig, library, cache);
                            await library.UpdateGameAsync(matchedGame);
                            if (mediaChanged)
                            {
                                result.Logs.Add($"Synced media for: {matchedGame.Name}");
                            }
                            result.Updated++;
                        }
                        result.Processed++;
                        continue;
                    }

                    bool isNew = matchedGame == null;
                    var game = matchedGame ?? new Game(displayTitle);
                    if (isNew)
                    {
                        if (string.IsNullOrWhiteSpace(game.Id))
                        {
                            game.Id = Ulid.New().ToString();
                        }
                        allGames.Add(game);
                    }

                    await ApplyGameDataAsync(game, gameId, entry, sourceConfig, library, cache);

                    if (syncMedia)
                    {
                        await ApplyMediaAsync(game, entry, library);
                    }

                    if (isNew)
                    {
                        await library.AddGameAsync(game);
                        result.Added++;
                        result.Logs.Add($"Added new game: {game.Name}");
                    }
                    else
                    {
                        await library.UpdateGameAsync(game);
                        result.Updated++;
                        result.Logs.Add($"Updated game: {game.Name}");
                    }

                    result.Processed++;
                }
                catch (Exception ex)
                {
                    result.Errors.Add($"Error syncing '{displayTitle}' ({gameId}): {ex.Message}");
                }
            }

            return result;
        }

        internal static Game? MatchGame(
            string gameId,
            ManifestEntry entry,
            SourceConfig? sourceConfig,
            List<Game> allGames,
            Dictionary<string, string>? sourceNamesById = null,
            Dictionary<string, Platform>? platformsById = null)
        {
            sourceNamesById ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            platformsById ??= new Dictionary<string, Platform>(StringComparer.OrdinalIgnoreCase);

            // 1. Match by global_id (gamebox.global ExternalIdentifier OR Playnite Game.Id)
            if (!string.IsNullOrWhiteSpace(entry.global_id))
            {
                var globalId = entry.global_id.Trim();
                var byGlobal = allGames.FirstOrDefault(g =>
                    string.Equals(g.Id, globalId, StringComparison.OrdinalIgnoreCase) ||
                    HasExternalId(g, ExtIdGlobal, globalId));
                if (byGlobal != null)
                {
                    return byGlobal;
                }
            }

            var resolvedSourceId = ResolveSourceId(entry, sourceConfig);
            var resolvedSourceName = ResolveSourceName(entry, sourceConfig);

            // 2. Match by GameBox ExternalIdentifier (gamebox.game + gamebox.source)
            if (!string.IsNullOrWhiteSpace(gameId))
            {
                var byExtGame = allGames.FirstOrDefault(g =>
                    HasExternalId(g, ExtIdGame, gameId) &&
                    GameMatchesSource(g, resolvedSourceId, resolvedSourceName, sourceNamesById));
                if (byExtGame != null)
                {
                    return byExtGame;
                }
            }

            // 3. Match by Playnite native LibraryGameId + matching Source/Library
            if (!string.IsNullOrWhiteSpace(gameId))
            {
                var byLibraryGameId = allGames.FirstOrDefault(g =>
                    !string.IsNullOrWhiteSpace(g.LibraryGameId) &&
                    string.Equals(g.LibraryGameId, gameId, StringComparison.OrdinalIgnoreCase) &&
                    GameMatchesSource(g, resolvedSourceId, resolvedSourceName, sourceNamesById));
                if (byLibraryGameId != null)
                {
                    return byLibraryGameId;
                }
            }

            // 4. Match by normalized InstallDirectory (or folder name within same source)
            var normalizedDir = NormalizePath(entry.game_dir);
            if (!string.IsNullOrEmpty(normalizedDir))
            {
                var byExactDir = allGames.FirstOrDefault(g =>
                    !string.IsNullOrEmpty(g.InstallDirectory) &&
                    string.Equals(NormalizePath(g.InstallDirectory), normalizedDir, StringComparison.OrdinalIgnoreCase));
                if (byExactDir != null)
                {
                    return byExactDir;
                }
            }

            var folderName = !string.IsNullOrWhiteSpace(entry.game_folder)
                ? entry.game_folder.Trim()
                : (!string.IsNullOrEmpty(normalizedDir) ? Path.GetFileName(normalizedDir) : string.Empty);

            if (!string.IsNullOrEmpty(folderName))
            {
                var byFolder = allGames.FirstOrDefault(g =>
                    !string.IsNullOrWhiteSpace(g.InstallDirectory) &&
                    string.Equals(Path.GetFileName(NormalizePath(g.InstallDirectory)), folderName, StringComparison.OrdinalIgnoreCase) &&
                    GameMatchesSource(g, resolvedSourceId, resolvedSourceName, sourceNamesById));
                if (byFolder != null)
                {
                    return byFolder;
                }
            }

            // 5. Fallback: Match by normalized Title + Platform (when platform can be checked)
            var targetTitle = !string.IsNullOrWhiteSpace(entry.metadata?.title)
                ? entry.metadata.title!.Trim()
                : (entry.game_name ?? string.Empty).Trim();

            if (!string.IsNullOrWhiteSpace(targetTitle))
            {
                var targetPlatformName = ResolvePlatformName(entry, sourceConfig);
                var targetPlatformId = ResolvePlatformId(entry, sourceConfig);

                var byTitleAndSource = allGames.FirstOrDefault(g =>
                    TitleMatches(g.Name, targetTitle) &&
                    GameMatchesSource(g, resolvedSourceId, resolvedSourceName, sourceNamesById) &&
                    GameMatchesPlatform(g, targetPlatformId, targetPlatformName, platformsById));
                if (byTitleAndSource != null)
                {
                    return byTitleAndSource;
                }

                var byTitleAndPlatform = allGames.FirstOrDefault(g =>
                    TitleMatches(g.Name, targetTitle) &&
                    GameMatchesPlatform(g, targetPlatformId, targetPlatformName, platformsById));
                if (byTitleAndPlatform != null)
                {
                    return byTitleAndPlatform;
                }
            }

            return null;
        }

        private static bool HasExternalId(Game game, string typeId, string value)
        {
            if (game.ExternalIdentifiers == null || game.ExternalIdentifiers.Count == 0)
            {
                return false;
            }
            return game.ExternalIdentifiers.Any(e =>
                string.Equals(e.TypeId, typeId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(e.IdValue, value, StringComparison.OrdinalIgnoreCase));
        }

        private static bool GameMatchesSource(
            Game game,
            string resolvedSourceId,
            string resolvedSourceName,
            Dictionary<string, string> sourceNamesById)
        {
            if (string.IsNullOrEmpty(resolvedSourceId) && string.IsNullOrEmpty(resolvedSourceName))
            {
                return true;
            }

            if (!string.IsNullOrEmpty(resolvedSourceId) && HasExternalId(game, ExtIdSource, resolvedSourceId))
            {
                return true;
            }

            if (!string.IsNullOrEmpty(game.SourceId) && sourceNamesById.TryGetValue(game.SourceId, out var existingSourceName))
            {
                if ((!string.IsNullOrEmpty(resolvedSourceName) && string.Equals(existingSourceName, resolvedSourceName, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(resolvedSourceId) && string.Equals(existingSourceName, resolvedSourceId, StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }

            if (!string.IsNullOrEmpty(game.LibraryId))
            {
                if (!string.IsNullOrEmpty(resolvedSourceId) &&
                    game.LibraryId.Contains(resolvedSourceId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                if (!string.IsNullOrEmpty(resolvedSourceName) &&
                    game.LibraryId.Contains(resolvedSourceName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool GameMatchesPlatform(
            Game game,
            string targetPlatformId,
            string targetPlatformName,
            Dictionary<string, Platform> platformsById)
        {
            if (string.IsNullOrEmpty(targetPlatformId) && string.IsNullOrEmpty(targetPlatformName))
            {
                return true;
            }

            if (game.PlatformIds == null || game.PlatformIds.Count == 0)
            {
                return true;
            }

            var expectedSpec = ResolvePlatformSpecId(targetPlatformId, targetPlatformName);
            foreach (var pid in game.PlatformIds)
            {
                if (platformsById.TryGetValue(pid, out var p))
                {
                    if (!string.IsNullOrEmpty(expectedSpec) &&
                        string.Equals(p.SpecificationId, expectedSpec, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                    if (!string.IsNullOrEmpty(targetPlatformName) &&
                        string.Equals(p.Name, targetPlatformName, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                    if (!string.IsNullOrEmpty(targetPlatformId) &&
                        string.Equals(p.Name, targetPlatformId, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool TitleMatches(string? left, string right)
        {
            if (string.IsNullOrWhiteSpace(left))
            {
                return false;
            }
            if (string.Equals(left.Trim(), right, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            return string.Equals(NormalizeTitle(left), NormalizeTitle(right), StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeTitle(string text)
        {
            var chars = text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray();
            return new string(chars);
        }

        internal static string NormalizePath(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }
            return path.Trim().Replace('/', '\\').TrimEnd('\\');
        }

        internal static string ResolvePath(string? path, bool resolveRelative, string? baseDir)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }
            var trimmed = path.Trim();
            if (Path.IsPathRooted(trimmed) || trimmed.Contains("://", StringComparison.Ordinal))
            {
                return trimmed;
            }
            if (resolveRelative && !string.IsNullOrWhiteSpace(baseDir))
            {
                var rel = trimmed.StartsWith("./", StringComparison.Ordinal) || trimmed.StartsWith(".\\", StringComparison.Ordinal)
                    ? trimmed.Substring(2)
                    : trimmed;
                return Path.Combine(baseDir.Trim(), rel.Replace('/', Path.DirectorySeparatorChar));
            }
            return trimmed;
        }

        private static async Task ApplyGameDataAsync(
            Game game,
            string gameId,
            ManifestEntry entry,
            SourceConfig? sourceConfig,
            IPlayniteLibraryGateway library,
            SyncLookupCache cache)
        {
            var effectiveTitle = !string.IsNullOrWhiteSpace(entry.metadata?.title)
                ? entry.metadata.title!.Trim()
                : (!string.IsNullOrWhiteSpace(entry.game_name) ? entry.game_name!.Trim() : gameId);

            if (!string.IsNullOrWhiteSpace(effectiveTitle))
            {
                game.Name = effectiveTitle;
            }

            var resolvedSourceId = ResolveSourceId(entry, sourceConfig);
            if (!string.IsNullOrEmpty(gameId) && string.IsNullOrWhiteSpace(game.LibraryGameId))
            {
                game.LibraryGameId = gameId;
            }

            var effectiveGameDir = !string.IsNullOrWhiteSpace(entry.game_dir) ? entry.game_dir.Trim() : string.Empty;
            if (!string.IsNullOrEmpty(effectiveGameDir))
            {
                game.InstallDirectory = effectiveGameDir;
            }

            var resolvedSourceName = ResolveSourceName(entry, sourceConfig);
            if (!string.IsNullOrWhiteSpace(resolvedSourceName))
            {
                var src = await EnsureSourceAsync(resolvedSourceName, library, cache);
                game.SourceId = src.Id;
            }

            var resolvedPlatformName = ResolvePlatformName(entry, sourceConfig);
            var resolvedPlatformId = ResolvePlatformId(entry, sourceConfig);
            if (!string.IsNullOrWhiteSpace(resolvedPlatformName) || !string.IsNullOrWhiteSpace(resolvedPlatformId))
            {
                var plat = await EnsurePlatformAsync(resolvedPlatformId, resolvedPlatformName, library, cache);
                game.PlatformIds ??= new HashSet<string>();
                game.PlatformIds.Add(plat.Id);
            }

            if (entry.is_installed.HasValue)
            {
                game.InstallState = entry.is_installed.Value ? InstallState.Installed : InstallState.Uninstalled;
            }
            if (entry.is_favorite.HasValue)
            {
                game.Favorite = entry.is_favorite.Value;
            }
            if (entry.is_hidden.HasValue)
            {
                game.Hidden = entry.is_hidden.Value;
            }
            if (entry.install_size_bytes.HasValue && entry.install_size_bytes.Value > 0)
            {
                game.InstallSize = (ulong)entry.install_size_bytes.Value;
            }
            if (!string.IsNullOrWhiteSpace(entry.progress))
            {
                var comp = await EnsureCompletionStatusAsync(entry.progress.Trim(), library, cache);
                game.CompletionStatusId = comp.Id;
            }

            if (entry.metadata != null)
            {
                if (entry.metadata.description != null)
                {
                    var existingDesc = library.GetGameDescription(game.Id);
                    var format = HtmlTagRegex.IsMatch(entry.metadata.description)
                        ? GameDescriptionFormat.HTML
                        : GameDescriptionFormat.Markdown;
                    var desc = existingDesc ?? new GameDescription(game.Id, entry.metadata.description, format);
                    desc.Id = game.Id;
                    desc.Text = entry.metadata.description;
                    desc.Format = format;
                    await library.SaveGameDescriptionAsync(desc, isNew: existingDesc == null);
                }

                if (entry.metadata.developers != null && entry.metadata.developers.Count > 0)
                {
                    game.DeveloperIds = await EnsureNamedEntitiesAsync(
                        entry.metadata.developers, cache.CompaniesByName, name => new Company(name), library.AddCompanyAsync);
                }
                if (entry.metadata.publishers != null && entry.metadata.publishers.Count > 0)
                {
                    game.PublisherIds = await EnsureNamedEntitiesAsync(
                        entry.metadata.publishers, cache.CompaniesByName, name => new Company(name), library.AddCompanyAsync);
                }
                if (entry.metadata.genres != null && entry.metadata.genres.Count > 0)
                {
                    game.GenreIds = await EnsureNamedEntitiesAsync(
                        entry.metadata.genres, cache.GenresByName, name => new Genre(name), library.AddGenreAsync);
                }

                var combinedFeatures = new List<string>();
                if (entry.metadata.features != null) combinedFeatures.AddRange(entry.metadata.features);
                if (entry.metadata.play_modes != null) combinedFeatures.AddRange(entry.metadata.play_modes);
                if (combinedFeatures.Count > 0)
                {
                    game.FeatureIds = await EnsureNamedEntitiesAsync(
                        combinedFeatures, cache.FeaturesByName, name => new Feature(name), library.AddFeatureAsync);
                }

                if (entry.metadata.tags != null && entry.metadata.tags.Count > 0)
                {
                    game.TagIds = await EnsureNamedEntitiesAsync(
                        entry.metadata.tags, cache.TagsByName, name => new Tag(name), library.AddTagAsync);
                }
                if (entry.metadata.series != null && entry.metadata.series.Count > 0)
                {
                    game.SeriesIds = await EnsureNamedEntitiesAsync(
                        entry.metadata.series, cache.SeriesByName, name => new Series(name), library.AddSeriesAsync);
                }
                if (entry.metadata.age_ratings != null && entry.metadata.age_ratings.Count > 0)
                {
                    game.AgeRatingIds = await EnsureNamedEntitiesAsync(
                        entry.metadata.age_ratings, cache.AgeRatingsByName, name => new AgeRating(name), library.AddAgeRatingAsync);
                }
                if (entry.metadata.regions != null && entry.metadata.regions.Count > 0)
                {
                    game.RegionIds = await EnsureRegionsAsync(entry.metadata.regions, library, cache);
                }
                if (TryParsePartialDate(entry.metadata.release_date, out var releaseDate))
                {
                    game.ReleaseDate = releaseDate;
                }
                if (entry.metadata.critic_score.HasValue && entry.metadata.critic_score.Value >= 0)
                {
                    game.CriticScore = Math.Clamp(entry.metadata.critic_score.Value, 0, 100);
                }
                if (entry.metadata.community_score.HasValue && entry.metadata.community_score.Value >= 0)
                {
                    game.CommunityScore = Math.Clamp(entry.metadata.community_score.Value, 0, 100);
                }

                await ApplyLinksAsync(game, entry.metadata.links, entry.metadata.video_url, library, cache);
            }

            await ApplyGameActionsAsync(game, entry, resolvedSourceId, effectiveGameDir, library);
            await UpsertGameBoxIdentifiersAsync(game, gameId, entry, sourceConfig, library, cache);
        }

        private static async Task ApplyLinksAsync(
            Game game,
            Dictionary<string, string>? links,
            string? videoUrl,
            IPlayniteLibraryGateway library,
            SyncLookupCache cache)
        {
            if ((links == null || links.Count == 0) && string.IsNullOrWhiteSpace(videoUrl))
            {
                return;
            }

            game.Links ??= new System.Collections.ObjectModel.ObservableCollection<WebLink>();

            if (links != null)
            {
                foreach (var kvp in links)
                {
                    if (string.IsNullOrWhiteSpace(kvp.Key) || string.IsNullOrWhiteSpace(kvp.Value))
                    {
                        continue;
                    }
                    var typeId = await EnsureWebLinkTypeAsync(kvp.Key.Trim(), library, cache);
                    UpsertWebLink(game, typeId, kvp.Value.Trim());
                }
            }

            if (!string.IsNullOrWhiteSpace(videoUrl))
            {
                var ytTypeId = await EnsureWebLinkTypeAsync("youtube", library, cache);
                bool hasVideo = game.Links.Any(l =>
                    string.Equals(l.TypeId, ytTypeId, StringComparison.OrdinalIgnoreCase));
                if (!hasVideo)
                {
                    UpsertWebLink(game, ytTypeId, videoUrl.Trim());
                }
            }
        }

        private static void UpsertWebLink(Game game, string typeId, string url)
        {
            game.Links ??= new System.Collections.ObjectModel.ObservableCollection<WebLink>();
            var existing = game.Links.FirstOrDefault(l =>
                string.Equals(l.TypeId, typeId, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                existing.Url = url;
            }
            else
            {
                game.Links.Add(new WebLink(typeId, url));
            }
        }

        private static async Task ApplyGameActionsAsync(
            Game game,
            ManifestEntry entry,
            string resolvedSourceId,
            string effectiveGameDir,
            IPlayniteLibraryGateway library)
        {
            var resolvedAppPath = ResolvePath(entry.application_path, !string.Equals(resolvedSourceId, "steam", StringComparison.OrdinalIgnoreCase), effectiveGameDir);
            var resolvedConfigPath = ResolvePath(entry.config_app_path, !string.Equals(resolvedSourceId, "steam", StringComparison.OrdinalIgnoreCase), effectiveGameDir);

            bool hasAnyActionInput = !string.IsNullOrWhiteSpace(resolvedAppPath) ||
                                     !string.IsNullOrWhiteSpace(resolvedConfigPath) ||
                                     (entry.addl_apps != null && entry.addl_apps.Count > 0);
            if (!hasAnyActionInput)
            {
                return;
            }

            game.GameActionIds ??= new List<string>();
            var existingActions = game.GameActionIds
                .Select(id => library.GetGameAction(id))
                .Where(a => a != null)
                .Cast<FileGameAction>()
                .ToList();

            if (!string.IsNullOrWhiteSpace(resolvedAppPath))
            {
                var playAction = existingActions.FirstOrDefault(a => a.IsPlayAction);
                bool isNew = playAction == null;
                playAction ??= new FileGameAction();
                playAction.Name = "Play";
                playAction.IsPlayAction = true;
                playAction.Path = resolvedAppPath;
                if (entry.application_arguments != null)
                {
                    playAction.Arguments = entry.application_arguments;
                }
                if (!string.IsNullOrWhiteSpace(effectiveGameDir) &&
                    !resolvedAppPath.Contains("://", StringComparison.Ordinal))
                {
                    var appDir = Path.GetDirectoryName(resolvedAppPath);
                    playAction.WorkingDir = !string.IsNullOrWhiteSpace(appDir) ? appDir : effectiveGameDir;
                }

                await library.SaveGameActionAsync(playAction, isNew);
                if (!game.GameActionIds.Contains(playAction.Id, StringComparer.OrdinalIgnoreCase))
                {
                    game.GameActionIds.Insert(0, playAction.Id);
                    existingActions.Add(playAction);
                }
            }

            if (!string.IsNullOrWhiteSpace(resolvedConfigPath))
            {
                var cfgAction = existingActions.FirstOrDefault(a =>
                    !a.IsPlayAction && string.Equals(a.Name, "Configure", StringComparison.OrdinalIgnoreCase));
                bool isNew = cfgAction == null;
                cfgAction ??= new FileGameAction();
                cfgAction.Name = "Configure";
                cfgAction.IsPlayAction = false;
                cfgAction.Path = resolvedConfigPath;
                if (entry.config_app_arguments != null)
                {
                    cfgAction.Arguments = entry.config_app_arguments;
                }

                await library.SaveGameActionAsync(cfgAction, isNew);
                if (!game.GameActionIds.Contains(cfgAction.Id, StringComparer.OrdinalIgnoreCase))
                {
                    game.GameActionIds.Add(cfgAction.Id);
                    existingActions.Add(cfgAction);
                }
            }

            if (entry.addl_apps != null)
            {
                foreach (var appConfig in entry.addl_apps)
                {
                    var appName = (appConfig.app_name ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(appName) || string.IsNullOrWhiteSpace(appConfig.app_path))
                    {
                        continue;
                    }

                    var matched = existingActions.FirstOrDefault(a =>
                        !a.IsPlayAction && string.Equals(a.Name, appName, StringComparison.OrdinalIgnoreCase));
                    bool isNew = matched == null;
                    matched ??= new FileGameAction();
                    matched.Name = appName;
                    matched.IsPlayAction = false;
                    matched.Path = ResolvePath(appConfig.app_path, true, effectiveGameDir);
                    if (appConfig.app_arguments != null)
                    {
                        matched.Arguments = appConfig.app_arguments;
                    }

                    await library.SaveGameActionAsync(matched, isNew);
                    if (!game.GameActionIds.Contains(matched.Id, StringComparer.OrdinalIgnoreCase))
                    {
                        game.GameActionIds.Add(matched.Id);
                        existingActions.Add(matched);
                    }
                }
            }
        }

        private static async Task<bool> ApplyMediaAsync(
            Game game,
            ManifestEntry entry,
            IPlayniteLibraryGateway library)
        {
            if (entry.media == null)
            {
                return false;
            }

            var mediaDir = entry.media.media_dir;
            var metadataDir = entry.metadata?.metadata_dir;
            if (string.IsNullOrWhiteSpace(mediaDir) && string.IsNullOrWhiteSpace(metadataDir))
            {
                return false;
            }

            var imagePaths = entry.media.image_paths;
            if (imagePaths == null || imagePaths.Count == 0)
            {
                return false;
            }

            bool anyChanged = false;
            game.MediaFiles ??= new System.Collections.ObjectModel.ObservableCollection<GameMediaFile>();

            var slots = new[]
            {
                (MediaDataId: BuiltInGameDataId.DesktopIcon, BaseName: "icon", Keys: new[] { "icon" }),
                (MediaDataId: BuiltInGameDataId.DesktopCover, BaseName: "cover", Keys: new[] { "cover", "box_front", "poster" }),
                (MediaDataId: BuiltInGameDataId.DesktopBackground, BaseName: "background", Keys: new[] { "background", "hero", "fanart" })
            };

            foreach (var slot in slots)
            {
                string? sourceFile = FindFirstExistingImage(imagePaths, slot.Keys, mediaDir, metadataDir);
                if (sourceFile == null)
                {
                    continue;
                }

                var ext = Path.GetExtension(sourceFile);
                if (string.IsNullOrWhiteSpace(ext))
                {
                    ext = ".png";
                }

                var existingEntry = game.MediaFiles.FirstOrDefault(m =>
                    string.Equals(m.Type, slot.MediaDataId, StringComparison.OrdinalIgnoreCase));

                if (existingEntry != null && !string.IsNullOrWhiteSpace(existingEntry.Path))
                {
                    library.RemoveMediaFile(existingEntry.Path);
                }

                var storedPath = await library.AddMediaFileAsync(sourceFile, game.Id, $"{slot.BaseName}{ext}");
                if (string.IsNullOrWhiteSpace(storedPath))
                {
                    continue;
                }

                if (existingEntry != null)
                {
                    existingEntry.Path = storedPath;
                }
                else
                {
                    game.MediaFiles.Add(new GameMediaFile(slot.MediaDataId, storedPath));
                }
                anyChanged = true;
            }

            return anyChanged;
        }

        private static string? FindFirstExistingImage(
            Dictionary<string, string> imagePaths,
            string[] candidateKeys,
            string? mediaDir,
            string? metadataDir)
        {
            foreach (var candidateKey in candidateKeys)
            {
                foreach (var kvp in imagePaths)
                {
                    if (!string.Equals(kvp.Key, candidateKey, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    var resolved = ResolveMediaFile(mediaDir, metadataDir, kvp.Value);
                    if (resolved != null)
                    {
                        return resolved;
                    }
                }
            }
            return null;
        }

        internal static string? ResolveMediaFile(string? mediaDir, string? metadataDir, string? relPath)
        {
            if (string.IsNullOrWhiteSpace(relPath))
            {
                return null;
            }
            if (!string.IsNullOrWhiteSpace(mediaDir))
            {
                var candidate = ResolvePath(relPath, true, mediaDir);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            if (!string.IsNullOrWhiteSpace(metadataDir))
            {
                var candidate = ResolvePath(relPath, true, metadataDir);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            return Path.IsPathRooted(relPath) && File.Exists(relPath) ? relPath : null;
        }

        private static async Task UpsertGameBoxIdentifiersAsync(
            Game game,
            string gameId,
            ManifestEntry entry,
            SourceConfig? sourceConfig,
            IPlayniteLibraryGateway library,
            SyncLookupCache cache)
        {
            await EnsureGameBoxExternalIdTypesAsync(library, cache);
            game.ExternalIdentifiers ??= new System.Collections.ObjectModel.ObservableCollection<ExternalIdentifier>();

            UpsertExternalId(game, ExtIdGlobal, !string.IsNullOrWhiteSpace(entry.global_id) ? entry.global_id.Trim() : game.Id);
            if (!string.IsNullOrWhiteSpace(gameId))
            {
                UpsertExternalId(game, ExtIdGame, gameId.Trim());
            }

            var sourceId = ResolveSourceId(entry, sourceConfig);
            if (!string.IsNullOrWhiteSpace(sourceId))
            {
                UpsertExternalId(game, ExtIdSource, sourceId);
            }

            var platformId = ResolvePlatformId(entry, sourceConfig);
            if (!string.IsNullOrWhiteSpace(platformId))
            {
                UpsertExternalId(game, ExtIdPlatform, platformId);
            }

            if (!string.IsNullOrWhiteSpace(entry.metadata_source) && !string.IsNullOrWhiteSpace(entry.metadata_id))
            {
                UpsertExternalId(game, ExtIdMetadata, $"{entry.metadata_source.Trim()}:{entry.metadata_id.Trim()}");
            }

            if (!string.IsNullOrWhiteSpace(entry.media_source) && !string.IsNullOrWhiteSpace(entry.media_id))
            {
                UpsertExternalId(game, ExtIdMedia, $"{entry.media_source.Trim()}:{entry.media_id.Trim()}");
            }
        }

        private static void UpsertExternalId(Game game, string typeId, string value)
        {
            game.ExternalIdentifiers ??= new System.Collections.ObjectModel.ObservableCollection<ExternalIdentifier>();
            var existing = game.ExternalIdentifiers.FirstOrDefault(e =>
                string.Equals(e.TypeId, typeId, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                existing.IdValue = value;
            }
            else
            {
                game.ExternalIdentifiers.Add(new ExternalIdentifier(typeId, value));
            }
        }

        internal static bool TryParsePartialDate(string? dateStr, out PartialDate? result)
        {
            result = null;
            if (string.IsNullOrWhiteSpace(dateStr))
            {
                return false;
            }

            var trimmed = dateStr.Trim();
            if (PartialDate.TryParse(trimmed, out var parsed) && parsed != null && parsed.Year > 0)
            {
                result = parsed;
                return true;
            }

            if (DateTime.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dt))
            {
                result = new PartialDate(dt.Year, dt.Month, dt.Day);
                return result.Year > 0;
            }

            return false;
        }

        private static SyncLookupCache BuildLookupCache(IPlayniteLibraryGateway library)
        {
            var cache = new SyncLookupCache
            {
                PlatformDefs = library.GetPlatformDefinitions(),
                RegionDefs = library.GetRegionDefinitions()
            };

            foreach (var s in library.GetSources())
            {
                if (!string.IsNullOrWhiteSpace(s.Name)) cache.SourcesByName[s.Name] = s;
            }
            foreach (var p in library.GetPlatforms())
            {
                if (!string.IsNullOrWhiteSpace(p.Name)) cache.PlatformsByName[p.Name] = p;
                if (!string.IsNullOrWhiteSpace(p.SpecificationId)) cache.PlatformsBySpec[p.SpecificationId] = p;
            }
            foreach (var c in library.GetCompanies())
            {
                if (!string.IsNullOrWhiteSpace(c.Name)) cache.CompaniesByName[c.Name] = c;
            }
            foreach (var g in library.GetGenres())
            {
                if (!string.IsNullOrWhiteSpace(g.Name)) cache.GenresByName[g.Name] = g;
            }
            foreach (var f in library.GetFeatures())
            {
                if (!string.IsNullOrWhiteSpace(f.Name)) cache.FeaturesByName[f.Name] = f;
            }
            foreach (var t in library.GetTags())
            {
                if (!string.IsNullOrWhiteSpace(t.Name)) cache.TagsByName[t.Name] = t;
            }
            foreach (var sr in library.GetSeries())
            {
                if (!string.IsNullOrWhiteSpace(sr.Name)) cache.SeriesByName[sr.Name] = sr;
            }
            foreach (var ar in library.GetAgeRatings())
            {
                if (!string.IsNullOrWhiteSpace(ar.Name)) cache.AgeRatingsByName[ar.Name] = ar;
            }
            foreach (var r in library.GetRegions())
            {
                if (!string.IsNullOrWhiteSpace(r.Name)) cache.RegionsByName[r.Name] = r;
            }
            foreach (var cs in library.GetCompletionStatuses())
            {
                if (!string.IsNullOrWhiteSpace(cs.Name)) cache.StatusesByName[cs.Name] = cs;
            }
            foreach (var ext in library.GetExternalIdentifierTypes())
            {
                if (!string.IsNullOrWhiteSpace(ext.Id)) cache.ExtIdTypesById[ext.Id] = ext;
            }
            foreach (var wl in library.GetWebLinkTypes())
            {
                if (!string.IsNullOrWhiteSpace(wl.Id)) cache.WebLinkTypesById[wl.Id] = wl;
            }

            return cache;
        }

        private static async Task EnsureGameBoxExternalIdTypesAsync(IPlayniteLibraryGateway library, SyncLookupCache cache)
        {
            var defs = new (string Id, string Name)[]
            {
                (ExtIdGlobal, "GameBox Global ID"),
                (ExtIdSource, "GameBox Source ID"),
                (ExtIdGame, "GameBox Game ID"),
                (ExtIdPlatform, "GameBox Platform ID"),
                (ExtIdMetadata, "GameBox Metadata Ref"),
                (ExtIdMedia, "GameBox Media Ref")
            };

            foreach (var (id, name) in defs)
            {
                if (!cache.ExtIdTypesById.ContainsKey(id))
                {
                    var item = new ExternalIdentifierType(id, name);
                    cache.ExtIdTypesById[id] = item;
                    await library.AddExternalIdentifierTypeAsync(item);
                }
            }
        }

        private static async Task<Source> EnsureSourceAsync(string name, IPlayniteLibraryGateway library, SyncLookupCache cache)
        {
            if (cache.SourcesByName.TryGetValue(name, out var existing))
            {
                return existing;
            }

            var created = new Source(name);
            cache.SourcesByName[name] = created;
            await library.AddSourceAsync(created);
            return created;
        }

        private static string ResolvePlatformSpecId(string platformId, string platformName)
        {
            if (!string.IsNullOrWhiteSpace(platformId) &&
                PlatformSpecAliases.TryGetValue(platformId.Trim(), out var mappedId))
            {
                return mappedId;
            }
            if (!string.IsNullOrWhiteSpace(platformName) &&
                PlatformSpecAliases.TryGetValue(platformName.Trim(), out var mappedName))
            {
                return mappedName;
            }
            return string.Empty;
        }

        private static async Task<Platform> EnsurePlatformAsync(
            string platformId,
            string platformName,
            IPlayniteLibraryGateway library,
            SyncLookupCache cache)
        {
            var specId = ResolvePlatformSpecId(platformId, platformName);
            if (!string.IsNullOrEmpty(specId) && cache.PlatformsBySpec.TryGetValue(specId, out var bySpec))
            {
                return bySpec;
            }

            var def = cache.PlatformDefs.FirstOrDefault(d =>
                (!string.IsNullOrEmpty(specId) && string.Equals(d.Id, specId, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(platformName) && string.Equals(d.Name, platformName, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(platformId) && string.Equals(d.Name, platformId, StringComparison.OrdinalIgnoreCase)));

            var lookupName = def?.Name ?? (!string.IsNullOrWhiteSpace(platformName) ? platformName : platformId);
            if (cache.PlatformsByName.TryGetValue(lookupName, out var byName))
            {
                return byName;
            }

            var created = new Platform(lookupName)
            {
                SpecificationId = def?.Id ?? specId
            };
            cache.PlatformsByName[lookupName] = created;
            if (!string.IsNullOrWhiteSpace(created.SpecificationId))
            {
                cache.PlatformsBySpec[created.SpecificationId] = created;
            }
            await library.AddPlatformAsync(created);
            return created;
        }

        private static async Task<CompletionStatus> EnsureCompletionStatusAsync(
            string name,
            IPlayniteLibraryGateway library,
            SyncLookupCache cache)
        {
            if (cache.StatusesByName.TryGetValue(name, out var existing))
            {
                return existing;
            }

            var created = new CompletionStatus(name);
            cache.StatusesByName[name] = created;
            await library.AddCompletionStatusAsync(created);
            return created;
        }

        private static async Task<string> EnsureWebLinkTypeAsync(
            string rawKey,
            IPlayniteLibraryGateway library,
            SyncLookupCache cache)
        {
            var typeId = WebLinkTypeAliases.TryGetValue(rawKey, out var mapped)
                ? mapped
                : rawKey.Trim().ToLowerInvariant().Replace(' ', '.');

            if (!cache.WebLinkTypesById.ContainsKey(typeId))
            {
                var display = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(typeId.Replace('.', ' ').Replace('_', ' '));
                var created = new WebLinkType(typeId, display);
                cache.WebLinkTypesById[typeId] = created;
                await library.AddWebLinkTypeAsync(created);
            }

            return typeId;
        }

        private static async Task<HashSet<string>> EnsureNamedEntitiesAsync<T>(
            IEnumerable<string> names,
            Dictionary<string, T> lookup,
            Func<string, T> factory,
            Func<T, Task> addAsync) where T : LibraryObject
        {
            var ids = new HashSet<string>();
            foreach (var raw in names)
            {
                var name = raw?.Trim();
                if (string.IsNullOrEmpty(name)) continue;
                if (!lookup.TryGetValue(name, out var item))
                {
                    item = factory(name);
                    lookup[name] = item;
                    await addAsync(item);
                }
                ids.Add(item.Id);
            }
            return ids;
        }

        private static async Task<HashSet<string>> EnsureRegionsAsync(
            IEnumerable<string> names,
            IPlayniteLibraryGateway library,
            SyncLookupCache cache)
        {
            var ids = new HashSet<string>();
            foreach (var raw in names)
            {
                var name = raw?.Trim();
                if (string.IsNullOrEmpty(name)) continue;

                var def = cache.RegionDefs.FirstOrDefault(r =>
                    string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(r.Id, name, StringComparison.OrdinalIgnoreCase) ||
                    (r.Codes != null && r.Codes.Contains(name, StringComparer.OrdinalIgnoreCase)));

                var lookupName = def?.Name ?? name;
                if (!cache.RegionsByName.TryGetValue(lookupName, out var item))
                {
                    item = new Region(lookupName)
                    {
                        SpecificationId = def?.Id ?? string.Empty
                    };
                    cache.RegionsByName[lookupName] = item;
                    await library.AddRegionAsync(item);
                }
                ids.Add(item.Id);
            }
            return ids;
        }
    }
}
