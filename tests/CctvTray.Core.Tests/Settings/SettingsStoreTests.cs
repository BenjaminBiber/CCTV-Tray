using System.Text.Json;
using System.Text.Json.Nodes;
using CctvTray.Core.Settings;

namespace CctvTray.Core.Tests.Settings;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cctvtray-tests-" + Guid.NewGuid().ToString("N"));

    public SettingsStoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string FilePath => Path.Combine(_dir, "settings.json");

    private static string Json(AppSettings s) => JsonSerializer.Serialize(s, SettingsJsonContext.Default.AppSettings);

    private static AppSettings Full() => new()
    {
        Cameras =
        [
            new Camera
            {
                Id = Guid.NewGuid(), Name = "Ziegen", StreamUrl = "https://h.net/hls/cam1/index.m3u8",
                Enabled = false, SourcePageUrl = "https://h.net/",
            },
        ],
        Flyout = new FlyoutSettings { WidthDip = 800 },
        Appearance = new AppearanceSettings
        {
            ColorLook = ColorLook.PhosphorGreen, Osd = false, Scanlines = false, Curvature = false, Flicker = false,
        },
        Playback = new PlaybackSettings { GraceSeconds = 0, RetrySeconds = 5, StallSeconds = 60, SequencerSeconds = 3 },
        Stream = new StreamSettings
        {
            VideoDevice = "HD Web Camera", AudioDevice = "Mikrofon (HD Web Camera)", Quality = StreamQuality.P1080,
            Port = 50000, Token = "abcdefghijklmnopqrstuv", BindAddress = "192.168.1.20",
        },
        Hotkey = "",
        SnapshotFolder = @"C:\Snaps",
        LastUpdateCheckUtc = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero),
    };

    [Fact]
    public void Roundtrip_AllFields()
    {
        var original = Full();
        new SettingsStore(FilePath).Save(original);

        var store = new SettingsStore(FilePath);
        var loaded = store.Load();

        Assert.False(store.IsFileInvalid);
        Assert.Equal(Json(original), Json(loaded));
        Assert.Contains("\"phosphorGreen\"", File.ReadAllText(FilePath));
        Assert.Contains("\"schemaVersion\": 2", File.ReadAllText(FilePath));
        Assert.Contains("\"quality\": \"1080p\"", File.ReadAllText(FilePath));
    }

    [Fact]
    public void FileWithoutStreamSection_GivesStreamDefaults()
    {
        File.WriteAllText(FilePath, """{ "schemaVersion": 2, "hotkey": "" }""");

        var store = new SettingsStore(FilePath);
        var loaded = store.Load();

        Assert.False(store.IsFileInvalid);
        Assert.Equal(new StreamSettings(), loaded.Stream);
        Assert.Equal(StreamQuality.P720, loaded.Stream.Quality);
        Assert.Equal(47110, loaded.Stream.Port);
    }

    [Fact]
    public void MissingFile_GivesDefaults()
    {
        var store = new SettingsStore(FilePath);

        Assert.Equal(Json(new AppSettings()), Json(store.Load()));
        Assert.False(store.IsFileInvalid);
        Assert.Null(store.LastError);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void SyntaxError_LeavesFileByteIdentical_AndUsesBackup()
    {
        var backup = Full();
        File.WriteAllText(FilePath + ".bak", Json(backup));
        File.WriteAllText(FilePath, "{");
        var before = File.ReadAllBytes(FilePath);

        var store = new SettingsStore(FilePath);
        var loaded = store.Load();

        Assert.True(store.IsFileInvalid);
        Assert.NotNull(store.LastError);
        Assert.Equal(Json(backup), Json(loaded));
        Assert.Equal(before, File.ReadAllBytes(FilePath));
    }

    [Fact]
    public void InvalidFile_WithoutBackup_GivesDefaults()
    {
        File.WriteAllText(FilePath, """{ "schemaVersion": 1, "playback": { "graceSeconds": 601 } }""");

        var store = new SettingsStore(FilePath);

        Assert.Equal(Json(new AppSettings()), Json(store.Load()));
        Assert.True(store.IsFileInvalid);
        Assert.Contains("graceSeconds", store.LastError);
    }

    [Theory]
    [InlineData("""{ "schemaVersion": 3 }""")]
    [InlineData("""{ "cameras": [] }""")]
    [InlineData("""{ "schemaVersion": 1, "unbekannt": true }""")]
    [InlineData("""{ "schemaVersion": 1, "hotkey": "Ctrl+" }""")]
    [InlineData("[]")]
    public void InvalidContent_IsInvalid(string content)
    {
        File.WriteAllText(FilePath, content);
        var store = new SettingsStore(FilePath);

        store.Load();

        Assert.True(store.IsFileInvalid);
        Assert.Equal(content, File.ReadAllText(FilePath));
    }

    [Fact]
    public void Save_IsBlocked_WhileFileInvalid()
    {
        File.WriteAllText(FilePath, "{");
        var store = new SettingsStore(FilePath);
        store.Load();

        Assert.Throws<InvalidOperationException>(() => store.Save(new AppSettings()));
        Assert.Equal("{", File.ReadAllText(FilePath));
    }

    [Fact]
    public void Save_RejectsInvalidSettings()
    {
        var store = new SettingsStore(FilePath);

        Assert.Throws<ArgumentException>(() => store.Save(new AppSettings { Hotkey = "Ctrl+" }));
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Save_WritesBackupOfPreviousFile_AndNoTmpRemains()
    {
        var store = new SettingsStore(FilePath);
        store.Save(new AppSettings { Hotkey = "Ctrl+Alt+A" });
        store.Save(new AppSettings { Hotkey = "Ctrl+Alt+B" });

        Assert.Contains("Ctrl+Alt+B", File.ReadAllText(FilePath));
        Assert.Contains("Ctrl+Alt+A", File.ReadAllText(FilePath + ".bak"));
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void Changed_IsRaisedOnLoadAndSave()
    {
        var store = new SettingsStore(FilePath);
        var count = 0;
        store.Changed += (_, _) => count++;

        store.Load();
        store.Save(new AppSettings());

        Assert.Equal(2, count);
    }

    [Fact]
    public void SchemaExample_LoadsWithoutErrors()
    {
        var schemaPath = Path.Combine(FindRepoRoot(), "specs", "001-cctv-tray", "contracts", "settings.schema.json");
        var example = JsonNode.Parse(File.ReadAllText(schemaPath))!["examples"]![0]!.ToJsonString();
        File.WriteAllText(FilePath, example);

        var store = new SettingsStore(FilePath);
        var loaded = store.Load();

        Assert.False(store.IsFileInvalid, store.LastError);
        Assert.Equal(2, loaded.Cameras.Count);
        Assert.True(loaded.Cameras[1].Enabled);
        Assert.Equal(60, loaded.Playback.GraceSeconds);
    }

    [Fact]
    public void Version1_WithSwitchGlitch_IsMigratedTo2()
    {
        File.WriteAllText(FilePath,
            """{ "schemaVersion": 1, "appearance": { "colorLook": "blackWhite", "switchGlitch": false } }""");

        var store = new SettingsStore(FilePath);
        var loaded = store.Load();

        Assert.False(store.IsFileInvalid, store.LastError);
        Assert.Equal(2, loaded.SchemaVersion);
        Assert.Equal(ColorLook.BlackWhite, loaded.Appearance.ColorLook);
    }

    [Fact]
    public void Migrate_1_to_2_RemovesSwitchGlitch()
    {
        var root = JsonNode.Parse("""{ "schemaVersion": 1, "appearance": { "osd": false, "switchGlitch": true } }""")!.AsObject();

        var migrated = SettingsMigrations.Migrate(root);

        Assert.Equal(2, (int)migrated["schemaVersion"]!);
        Assert.False(migrated["appearance"]!.AsObject().ContainsKey("switchGlitch"));
        Assert.False((bool)migrated["appearance"]!["osd"]!);
    }

    [Fact]
    public void PartialObjects_KeepDefaultsForMissingFields()
    {
        File.WriteAllText(FilePath, """{ "schemaVersion": 1, "appearance": { "colorLook": "blackWhite" } }""");

        var loaded = new SettingsStore(FilePath).Load();

        Assert.Equal(ColorLook.BlackWhite, loaded.Appearance.ColorLook);
        Assert.True(loaded.Appearance.Osd);
        Assert.Equal(640, loaded.Flyout.WidthDip);
        Assert.Equal("Ctrl+Alt+K", loaded.Hotkey);
    }

    [Fact]
    public void ResolveHome_UsesEnvironmentVariable_OrAppData()
    {
        var previous = Environment.GetEnvironmentVariable(SettingsStore.HomeVariable);
        try
        {
            Environment.SetEnvironmentVariable(SettingsStore.HomeVariable, _dir);
            Assert.Equal(Path.GetFullPath(_dir), SettingsStore.ResolveHome());
            Assert.Equal(Path.Combine(Path.GetFullPath(_dir), "settings.json"), new SettingsStore().FilePath);

            Environment.SetEnvironmentVariable(SettingsStore.HomeVariable, null);
            Assert.Equal(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CCTV Tray"),
                SettingsStore.ResolveHome());
        }
        finally
        {
            Environment.SetEnvironmentVariable(SettingsStore.HomeVariable, previous);
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CctvTray.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repo-Wurzel nicht gefunden.");
    }
}
