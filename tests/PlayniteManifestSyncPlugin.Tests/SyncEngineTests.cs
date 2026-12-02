using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Playnite;

namespace PlayniteManifestSyncPlugin.Tests
{
    internal sealed class InMemoryPlayniteLibraryGateway : IPlayniteLibraryGateway
    {
        public List<Game> Games { get; } = new List<Game>();
        public List<Platform> Platforms { get; } = new List<Platform>();
        public List<PlatformDefinition> PlatformDefinitions { get; } = new List<PlatformDefinition>
        {
            new PlatformDefinition("pc_windows", "PC (Windows)"),
            new PlatformDefinition("pc_dos", "PC (DOS)")
        };
        public List<Source> Sources { get; } = new List<Source>();
        public List<Company> Companies { get; } = new List<Company>();
        public List<Genre> Genres { get; } = new List<Genre>();
        public List<Feature> Features { get; } = new List<Feature>();
        public List<Tag> Tags { get; } = new List<Tag>();
        public List<Series> SeriesList { get; } = new List<Series>();
        public List<AgeRating> AgeRatings { get; } = new List<AgeRating>();
        public List<Region> Regions { get; } = new List<Region>();
        public List<RegionDefinition> RegionDefinitions { get; } = new List<RegionDefinition>
        {
            new RegionDefinition("world", "Worldwide")
        };
        public List<CompletionStatus> CompletionStatuses { get; } = new List<CompletionStatus>();
        public List<ExternalIdentifierType> ExternalIdentifierTypes { get; } = new List<ExternalIdentifierType>();
        public List<WebLinkType> WebLinkTypes { get; } = new List<WebLinkType>();
        public Dictionary<string, GameDescription> Descriptions { get; } = new Dictionary<string, GameDescription>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, GameAction> Actions { get; } = new Dictionary<string, GameAction>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> StoredMediaFiles { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public List<string> RemovedMediaFiles { get; } = new List<string>();

        public IReadOnlyList<Game> GetGames() => Games.ToList();
        public IReadOnlyList<Platform> GetPlatforms() => Platforms.ToList();
        public IReadOnlyList<PlatformDefinition> GetPlatformDefinitions() => PlatformDefinitions;
        public IReadOnlyList<Source> GetSources() => Sources.ToList();
        public IReadOnlyList<Company> GetCompanies() => Companies.ToList();
        public IReadOnlyList<Genre> GetGenres() => Genres.ToList();
        public IReadOnlyList<Feature> GetFeatures() => Features.ToList();
        public IReadOnlyList<Tag> GetTags() => Tags.ToList();
        public IReadOnlyList<Series> GetSeries() => SeriesList.ToList();
        public IReadOnlyList<AgeRating> GetAgeRatings() => AgeRatings.ToList();
        public IReadOnlyList<Region> GetRegions() => Regions.ToList();
        public IReadOnlyList<RegionDefinition> GetRegionDefinitions() => RegionDefinitions;
        public IReadOnlyList<CompletionStatus> GetCompletionStatuses() => CompletionStatuses.ToList();
        public IReadOnlyList<ExternalIdentifierType> GetExternalIdentifierTypes() => ExternalIdentifierTypes.ToList();
        public IReadOnlyList<WebLinkType> GetWebLinkTypes() => WebLinkTypes.ToList();
        public GameDescription? GetGameDescription(string gameId) => Descriptions.TryGetValue(gameId, out var d) ? d : null;
        public GameAction? GetGameAction(string actionId) => Actions.TryGetValue(actionId, out var a) ? a : null;

        public Task AddGameAsync(Game game)
        {
            Games.Add(game);
            return Task.CompletedTask;
        }

        public Task UpdateGameAsync(Game game)
        {
            if (!Games.Any(g => g.Id == game.Id))
            {
                Games.Add(game);
            }
            return Task.CompletedTask;
        }

        public Task AddPlatformAsync(Platform platform) { Platforms.Add(platform); return Task.CompletedTask; }
        public Task AddSourceAsync(Source source) { Sources.Add(source); return Task.CompletedTask; }
        public Task AddCompanyAsync(Company company) { Companies.Add(company); return Task.CompletedTask; }
        public Task AddGenreAsync(Genre genre) { Genres.Add(genre); return Task.CompletedTask; }
        public Task AddFeatureAsync(Feature feature) { Features.Add(feature); return Task.CompletedTask; }
        public Task AddTagAsync(Tag tag) { Tags.Add(tag); return Task.CompletedTask; }
        public Task AddSeriesAsync(Series series) { SeriesList.Add(series); return Task.CompletedTask; }
        public Task AddAgeRatingAsync(AgeRating ageRating) { AgeRatings.Add(ageRating); return Task.CompletedTask; }
        public Task AddRegionAsync(Region region) { Regions.Add(region); return Task.CompletedTask; }
        public Task AddCompletionStatusAsync(CompletionStatus status) { CompletionStatuses.Add(status); return Task.CompletedTask; }
        public Task AddExternalIdentifierTypeAsync(ExternalIdentifierType idType) { ExternalIdentifierTypes.Add(idType); return Task.CompletedTask; }
        public Task AddWebLinkTypeAsync(WebLinkType linkType) { WebLinkTypes.Add(linkType); return Task.CompletedTask; }

        public Task SaveGameDescriptionAsync(GameDescription description, bool isNew)
        {
            Descriptions[description.Id] = description;
            return Task.CompletedTask;
        }

        public Task SaveGameActionAsync(GameAction action, bool isNew)
        {
            Actions[action.Id] = action;
            return Task.CompletedTask;
        }

        public Task RemoveGameActionAsync(string actionId)
        {
            Actions.Remove(actionId);
            return Task.CompletedTask;
        }

        public Task<string?> AddMediaFileAsync(string sourceFilePath, string ownerGameId, string targetFileName)
        {
            var dbPath = $"{ownerGameId}/{targetFileName}";
            StoredMediaFiles[dbPath] = sourceFilePath;
            return Task.FromResult<string?>(dbPath);
        }

        public void RemoveMediaFile(string databasePath)
        {
            RemovedMediaFiles.Add(databasePath);
            StoredMediaFiles.Remove(databasePath);
        }
    }

    public sealed class SyncEngineTests : IDisposable
    {
        private readonly string _tempDir;

        public SyncEngineTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), $"PlayniteManifestSyncTests_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }
        }

        [Fact]
        public async Task SyncEntries_AddsNewV3GameWithAllMetadataLinksActionsAndMedia()
        {
            var mediaDir = Path.Combine(_tempDir, "media");
            Directory.CreateDirectory(mediaDir);
            var iconPath = Path.Combine(mediaDir, "icon.png");
            var coverPath = Path.Combine(mediaDir, "cover.jpg");
            var bgPath = Path.Combine(mediaDir, "background.jpg");
            File.WriteAllText(iconPath, "png");
            File.WriteAllText(coverPath, "jpg");
            File.WriteAllText(bgPath, "jpg");

            var gateway = new InMemoryPlayniteLibraryGateway();
            var source = new SourceConfig
            {
                Key = "windows_steam",
                ManifestName = "Windows - Steam",
                PlatformId = "windows",
                PlatformName = "Windows",
                SourceId = "steam",
                SourceName = "Steam"
            };

            var entry = new ManifestEntry
            {
                global_id = "gb-steam-413150",
                platform_id = "windows",
                platform_name = "Windows",
                source_id = "steam",
                source_name = "Steam",
                game_id = "413150",
                game_name = "Stardew Valley",
                game_dir = @"D:\Games\Stardew Valley",
                application_path = @"D:\Games\Stardew Valley\Stardew Valley.exe",
                is_installed = true,
                is_favorite = true,
                install_size_bytes = 640000000,
                progress = "Playing",
                metadata_source = "steam",
                metadata_id = "413150",
                media_source = "steam",
                media_id = "413150",
                metadata = new MetadataEntry
                {
                    title = "Stardew Valley",
                    release_date = "2016-02-26",
                    description = "<p>Farming RPG.</p>",
                    developers = new List<string> { "ConcernedApe" },
                    publishers = new List<string> { "ConcernedApe" },
                    genres = new List<string> { "RPG", "Simulation" },
                    play_modes = new List<string> { "Single-player", "Co-op" },
                    features = new List<string> { "Controller Support" },
                    tags = new List<string> { "Farming", "Pixel Graphics" },
                    series = new List<string> { "Stardew" },
                    age_ratings = new List<string> { "ESRB E10+" },
                    regions = new List<string> { "Worldwide" },
                    critic_score = 89,
                    community_score = 98,
                    links = new Dictionary<string, string>
                    {
                        ["steam"] = "https://store.steampowered.com/app/413150",
                        ["wikipedia"] = "https://en.wikipedia.org/wiki/Stardew_Valley"
                    }
                },
                media = new MediaEntry
                {
                    media_dir = mediaDir,
                    image_paths = new Dictionary<string, string>
                    {
                        ["icon"] = "icon.png",
                        ["cover"] = "cover.jpg",
                        ["background"] = "background.jpg"
                    }
                },
                addl_apps = new List<AddlAppConfig>
                {
                    new AddlAppConfig { app_name = "Backup Saves", app_path = @"C:\Tools\backup.bat", app_arguments = "--run" }
                }
            };

            var result = await PlayniteLibrarySyncEngine.ApplyDirectEntryAsync(entry, source, gateway, syncGames: true, syncMedia: true);

            Assert.Equal(1, result.Added);
            Assert.Empty(result.Errors);
            var game = Assert.Single(gateway.Games);
            Assert.Equal("Stardew Valley", game.Name);
            Assert.Equal("413150", game.LibraryGameId);
            Assert.Equal(@"D:\Games\Stardew Valley", game.InstallDirectory);
            Assert.Equal(InstallState.Installed, game.InstallState);
            Assert.True(game.Favorite);
            Assert.Equal(640000000UL, game.InstallSize);
            Assert.Equal(89, game.CriticScore);
            Assert.Equal(98, game.CommunityScore);
            Assert.NotNull(game.ReleaseDate);
            Assert.Equal(2016, game.ReleaseDate!.Year);
            Assert.Equal(2, game.ReleaseDate.Month);
            Assert.Equal(26, game.ReleaseDate.Day);

            Assert.Single(game.DeveloperIds!);
            Assert.Single(game.GenreIds!, id => gateway.Genres.First(g => g.Id == id).Name == "RPG");
            Assert.Equal(3, game.FeatureIds!.Count);
            Assert.Equal(2, game.TagIds!.Count);
            Assert.Contains(game.ExternalIdentifiers!, e => e.TypeId == PlayniteLibrarySyncEngine.ExtIdGame && e.IdValue == "413150");
            Assert.Contains(game.ExternalIdentifiers!, e => e.TypeId == PlayniteLibrarySyncEngine.ExtIdGlobal && e.IdValue == "gb-steam-413150");
            Assert.Contains(game.Links!, l => l.TypeId == "steam" && l.Url != null && l.Url.Contains("413150"));
            Assert.Equal(3, game.MediaFiles!.Count);
            Assert.Contains(game.MediaFiles, m => m.Type == BuiltInGameDataId.DesktopCover);

            var desc = gateway.GetGameDescription(game.Id);
            Assert.NotNull(desc);
            Assert.Equal(GameDescriptionFormat.HTML, desc!.Format);
            Assert.Equal("<p>Farming RPG.</p>", desc.Text);
            Assert.Equal(2, game.GameActionIds!.Count);
        }

        [Fact]
        public async Task SyncEntries_MatchesExistingPlayniteGameByLibraryGameIdAndInstallDirAndAttachesExtIds()
        {
            var gateway = new InMemoryPlayniteLibraryGateway();
            var steamSource = new Source("Steam");
            var windowsPlatform = new Platform("PC (Windows)") { SpecificationId = "pc_windows" };
            gateway.Sources.Add(steamSource);
            gateway.Platforms.Add(windowsPlatform);

            var existing = new Game("Existing Name")
            {
                LibraryGameId = "220",
                SourceId = steamSource.Id,
                PlatformIds = new HashSet<string> { windowsPlatform.Id },
                InstallDirectory = @"D:\Steam\steamapps\common\Half-Life 2"
            };
            gateway.Games.Add(existing);

            var source = new SourceConfig { Key = "windows_steam", PlatformId = "windows", SourceId = "steam", SourceName = "Steam" };
            var entry = new ManifestEntry
            {
                source_id = "steam",
                source_name = "Steam",
                platform_id = "windows",
                game_id = "220",
                game_name = "Half-Life 2",
                metadata = new MetadataEntry { title = "Half-Life 2", critic_score = 96 }
            };

            var result = await PlayniteLibrarySyncEngine.ApplyDirectEntryAsync(entry, source, gateway, syncGames: true, syncMedia: false);

            Assert.Equal(0, result.Added);
            Assert.Equal(1, result.Updated);
            Assert.Single(gateway.Games);
            Assert.Equal("Half-Life 2", existing.Name);
            Assert.Equal(96, existing.CriticScore);
            Assert.Contains(existing.ExternalIdentifiers!, e => e.TypeId == PlayniteLibrarySyncEngine.ExtIdGame && e.IdValue == "220");
            Assert.Contains(existing.ExternalIdentifiers!, e => e.TypeId == PlayniteLibrarySyncEngine.ExtIdSource && e.IdValue == "steam");
        }

        [Fact]
        public async Task SyncEntries_MatchesByInstallDirAndTitlePlatformFallback()
        {
            var gateway = new InMemoryPlayniteLibraryGateway();
            var win = new Platform("PC (Windows)") { SpecificationId = "pc_windows" };
            gateway.Platforms.Add(win);

            var byDir = new Game("Wrong Name")
            {
                InstallDirectory = @"D:\Games\Celeste\",
                PlatformIds = new HashSet<string> { win.Id }
            };
            var byTitle = new Game("Hollow Knight")
            {
                PlatformIds = new HashSet<string> { win.Id }
            };
            gateway.Games.Add(byDir);
            gateway.Games.Add(byTitle);

            var entries = new Dictionary<string, ManifestEntry>
            {
                ["celeste"] = new ManifestEntry
                {
                    game_id = "celeste",
                    game_name = "Celeste",
                    game_dir = @"D:\Games\Celeste",
                    source_id = "epic",
                    platform_id = "windows"
                },
                ["hollow"] = new ManifestEntry
                {
                    game_id = "hollow",
                    game_name = "Hollow Knight",
                    source_id = "gog",
                    platform_id = "windows"
                }
            };

            var result = await PlayniteLibrarySyncEngine.SyncEntriesAsync(entries, null, gateway, syncGames: true, syncMedia: false);

            Assert.Equal(0, result.Added);
            Assert.Equal(2, result.Updated);
            Assert.Equal("Celeste", byDir.Name);
            Assert.Contains(byTitle.ExternalIdentifiers!, e => e.TypeId == PlayniteLibrarySyncEngine.ExtIdGame && e.IdValue == "hollow");
        }

        [Fact]
        public async Task SyncSelectedGames_ResolvesManifestAndRespectsMediaOnlyScope()
        {
            var manifestPath = Path.Combine(_tempDir, "steam_manifest.json");
            var mediaDir = Path.Combine(_tempDir, "media_sel");
            Directory.CreateDirectory(mediaDir);
            File.WriteAllText(Path.Combine(mediaDir, "cover.jpg"), "jpg");

            var manifestJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, ManifestEntry>
            {
                ["1091500"] = new ManifestEntry
                {
                    game_id = "1091500",
                    game_name = "Cyberpunk 2077 — New Title",
                    source_id = "steam",
                    source_name = "Steam",
                    platform_id = "windows",
                    media = new MediaEntry
                    {
                        media_dir = mediaDir,
                        image_paths = new Dictionary<string, string> { ["cover"] = "cover.jpg" }
                    }
                }
            });
            File.WriteAllText(manifestPath, manifestJson);

            var gateway = new InMemoryPlayniteLibraryGateway();
            var existing = new Game("Cyberpunk Original")
            {
                LibraryGameId = "1091500"
            };
            var steamSource = new Source("Steam");
            existing.SourceId = steamSource.Id;
            gateway.Sources.Add(steamSource);
            gateway.Games.Add(existing);

            var sources = new List<SourceConfig>
            {
                new SourceConfig
                {
                    Key = "windows_steam",
                    ManifestName = "Windows - Steam",
                    ManifestPath = manifestPath,
                    PlatformId = "windows",
                    SourceId = "steam",
                    SourceName = "Steam",
                    IsValid = true
                }
            };

            var result = await PlayniteLibrarySyncEngine.SyncSelectedGamesAsync(
                new[] { existing }, sources, gateway, syncGames: false, syncMedia: true);

            Assert.Equal(1, result.Updated);
            Assert.Equal("Cyberpunk Original", existing.Name);
            Assert.Contains(existing.MediaFiles!, m => m.Type == BuiltInGameDataId.DesktopCover);
            Assert.Contains(existing.ExternalIdentifiers!, e => e.TypeId == PlayniteLibrarySyncEngine.ExtIdGame && e.IdValue == "1091500");
        }

        [Fact]
        public void ConfigManager_SaveLoadAndValidateRoundTripsCleanly()
        {
            var configPath = Path.Combine(_tempDir, "config.json");
            var manifestPath = Path.Combine(_tempDir, "manifest.json");
            File.WriteAllText(manifestPath, "{\"g1\":{\"game_id\":\"g1\",\"game_name\":\"Game One\"}}");

            var input = new List<SourceConfig>
            {
                new SourceConfig
                {
                    Key = "windows_local",
                    ManifestName = "Windows - Local",
                    ManifestPath = manifestPath,
                    PlatformId = "windows",
                    PlatformName = "PC (Windows)",
                    SourceId = "local",
                    SourceName = "Local"
                }
            };

            ConfigManager.SaveSources(configPath, input);
            var loaded = ConfigManager.LoadSources(configPath);
            ConfigManager.ValidateManifests(loaded);

            var src = Assert.Single(loaded);
            Assert.Equal("windows_local", src.Key);
            Assert.True(src.IsValid);
            Assert.Equal(1, src.GameCount);
        }
    }
}
