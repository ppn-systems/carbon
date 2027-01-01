// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Servers;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.App.Abstractions.Singleplayer.Storage;
using Carbon.App.Ui.Menu.Widgets;
using Carbon.Contracts.Common.Sidecar;
using Carbon.App.Menu;
using Carbon.App.Menu.Browsing;
using Carbon.App.Menu.Browsing.Worlds;
using Carbon.App.Scenes;
using Carbon.App.Scenes.Browsing;
using Carbon.App.Scenes.Browsing.Worlds;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Tests for world list Backup and Open Folder buttons, keyboard ring, and responsive layout (prompt 370).</summary>
[Collection("GameText")]
public sealed class WorldListBackupTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("carbon-world-list-backup-").FullName;
    private readonly IInputState _input = Substitute.For<IInputState>();
    private readonly ISceneDirector _scenes = Substitute.For<ISceneDirector>();
    private readonly IServerProbe _probe = Substitute.For<IServerProbe>();
    private readonly FileLocalWorldStore _worlds;
    private readonly MenuFlow _flow;
    private KeyboardSnapshot _keyboard = new(new bool[512], new bool[512]);
    private readonly MouseSnapshot _mouse = new(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);

    public WorldListBackupTests()
    {
        _ = GameText.Initialize("en");
        _input.Keyboard.Returns(_ => _keyboard);
        _input.Mouse.Returns(_ => _mouse);
        _worlds = new FileLocalWorldStore(Path.Combine(_dir, "worlds"));
        DesktopOptions options = new(TestMachine.Paths(), TestMachine.Resources)
        {
            Paths = new(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder)
            {
                WorldsDirectory = _worlds.RootDirectory,
                UserServersFile = Path.Combine(_dir, "user_servers.ini"),
                AccountFile = Path.Combine(_dir, "account.ini"),
            },
        };
        _flow = new MenuFlowBuilder
        {
            Session = QuietWorld.For<IWorldSession>(),
            Options = options,
            Camera = new Camera2D(1280f, 720f),
            Accounts = new FileRememberedAccountStore(options.Paths.AccountFile),
            Servers = ServerDirectory.FromIni(Carbon.Configuration.Ini.IniDocument.Parse(string.Empty), "127.0.0.1", 57207, [], new FileUserServerStore(options.Paths.UserServersFile)),
            Probe = _probe,
            Worlds = _worlds,
            LocalWorld = Substitute.For<ILocalWorld>(),
            Files = SettingsFiles.At(Path.Combine(_dir, "settings.ini")),
        }.Build();
    }

    public void Dispose()
    {
        _ = GameText.Initialize("en");
        _flow.Dispose();
        _scenes.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public async Task BackupButton_CreatesManualBackupAndShowsPathInStatus()
    {
        LocalWorldEntry entry = _worlds.Create("Backup Me", 123UL);
        _ = Directory.CreateDirectory(entry.DatabaseDirectory);
        File.WriteAllBytes(Path.Combine(entry.DatabaseDirectory, "snap_000001.dat"), [1, 2, 3, 4]);

        MenuStatus lastStatus = MenuStatus.None;
        LocalWorldList list = new(_worlds);
        _ = list.Reload();
        WorldListPage page = new(_flow, list, new WorldDraft(), status => lastStatus = status);
        _ = page.Layout(1280, page.BandTop, 720f - page.BandInset);

        MenuFrame click = new(_keyboard, CenterOf(page.Footer.BackupBounds), LeftDown: true, LeftPressed: true, Wheel: 0f, Dt: 0.016f, Time: 0f);
        _ = page.Update(in click);

        await Eventually.UntilAsync(
            () =>
            {
                MenuFrame idle = new(_keyboard, Vector2.Zero, LeftDown: false, LeftPressed: false, Wheel: 0f, Dt: 0.016f, Time: 0.1f);
                _ = page.Update(in idle);
                return !string.IsNullOrEmpty(lastStatus.Message);
            },
            "the manual backup finishes and updates the status line").ConfigureAwait(true);

        lastStatus.IsError.Should().BeFalse();
        lastStatus.Message.Should().Contain("world-backups").And.Contain(entry.Id);
        Directory.GetFiles(LocalWorldBackup.DirectoryFor(entry), "manual-*.zip").Should().ContainSingle();
    }

    [Fact]
    public async Task BackupButton_WhenWorldIsLocked_ReportsWorldOpenError()
    {
        LocalWorldEntry entry = _worlds.Create("Open World", 123UL);
        _ = Directory.CreateDirectory(entry.DatabaseDirectory);
        File.WriteAllBytes(Path.Combine(entry.DatabaseDirectory, "snap_000001.dat"), [1, 2, 3, 4]);
        using FileStream lockFile = new(Path.Combine(entry.WorldDirectory, "world.lock"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);

        MenuStatus lastStatus = MenuStatus.None;
        LocalWorldList list = new(_worlds);
        _ = list.Reload();
        WorldListPage page = new(_flow, list, new WorldDraft(), status => lastStatus = status);
        _ = page.Layout(1280, page.BandTop, 720f - page.BandInset);

        MenuFrame click = new(_keyboard, CenterOf(page.Footer.BackupBounds), LeftDown: true, LeftPressed: true, Wheel: 0f, Dt: 0.016f, Time: 0f);
        _ = page.Update(in click);

        await Eventually.UntilAsync(
            () =>
            {
                MenuFrame idle = new(_keyboard, Vector2.Zero, LeftDown: false, LeftPressed: false, Wheel: 0f, Dt: 0.016f, Time: 0.1f);
                _ = page.Update(in idle);
                return !string.IsNullOrEmpty(lastStatus.Message);
            },
            "the refused backup updates the status line").ConfigureAwait(true);

        lastStatus.IsError.Should().BeTrue();
        lastStatus.Message.Should().Be(GameText.Get("singleplayer.error.world_open"));
    }

    [Fact]
    public void OpenFolderButton_OpensSelectedWorldDirectory_AndReportsErrorOnFailure()
    {
        LocalWorldEntry entry = _worlds.Create("Folder World", 55UL);
        string? openedPath = null;
        bool shouldSucceed = true;
        MenuStatus lastStatus = MenuStatus.None;

        LocalWorldList list = new(_worlds);
        _ = list.Reload();
        WorldListPage page = new(
            _flow,
            list,
            new WorldDraft(),
            status => lastStatus = status,
            new WorldFolder(path =>
            {
                openedPath = path;
                return shouldSucceed;
            }));
        _ = page.Layout(1280, page.BandTop, 720f - page.BandInset);

        MenuFrame click = new(_keyboard, CenterOf(page.Footer.OpenFolderBounds), LeftDown: true, LeftPressed: true, Wheel: 0f, Dt: 0.016f, Time: 0f);
        _ = page.Update(in click);

        openedPath.Should().Be(entry.WorldDirectory);
        lastStatus.Should().Be(MenuStatus.None);

        shouldSucceed = false;
        _ = page.Update(in click);
        lastStatus.IsError.Should().BeTrue();
        lastStatus.Message.Should().Be(GameText.Get("singleplayer.status.folder_failed"));
    }

    [Fact]
    public void TabRing_ReachesBackupAndOpenFolderWhenSelected_AndSkipsWhenEmpty()
    {
        using SingleplayerWorldScene emptyScene = new(_flow);
        SceneContext context = this.CreateContext(1280, 720);
        emptyScene.Enter(context);

        this.PressOn(emptyScene, Key.Tab);
        emptyScene.List.Focus.Should().Be(WorldStop.Back);

        _ = _worlds.Create("Tab World", 7UL, allowCheats: false, GameMode.Survival);
        using SingleplayerWorldScene populatedScene = new(_flow);
        populatedScene.Enter(context);

        // From List: Play -> Create -> Edit -> Delete -> Recreate -> Backup -> OpenFolder -> Back
        for (int i = 0; i < 6; i++)
        {
            this.PressOn(populatedScene, Key.Tab);
        }

        populatedScene.List.Focus.Should().Be(WorldStop.Backup);
        this.PressOn(populatedScene, Key.Tab);
        populatedScene.List.Focus.Should().Be(WorldStop.OpenFolder);
        this.PressOn(populatedScene, Key.Tab);
        populatedScene.List.Focus.Should().Be(WorldStop.Back);
    }

    [Fact]
    public void EmptyList_OffersCreateInTheBox_AndEnterTakesIt()
    {
        using SingleplayerWorldScene scene = new(_flow);
        SceneContext context = this.CreateContext(1280, 720);
        scene.Enter(context);
        scene.Update(context, 0.016);

        WorldFooter footer = scene.List.Footer;
        scene.List.Focus.Should().Be(WorldStop.Create, "it is the one thing to do");
        footer.CreateStyle.Should().Be(MenuButtonStyle.Primary);
        (footer.CreateBounds.Width, footer.CreateBounds.Height).Should().Be((240f, 40f));
        footer.CreateBounds.Bottom.Should().BeLessThan(footer.BackBounds.Y, "Create stands in the box above Back");
        footer.PlayBounds.Should().Be(default(RectangleF));
        footer.EditBounds.Should().Be(default(RectangleF));
        footer.DeleteBounds.Should().Be(default(RectangleF));
        footer.RecreateBounds.Should().Be(default(RectangleF));
        footer.BackupBounds.Should().Be(default(RectangleF));
        footer.OpenFolderBounds.Should().Be(default(RectangleF));

        this.PressOn(scene, Key.Enter);

        scene.IsCreateMode.Should().BeTrue();
    }

    [Fact]
    public void ListWithAWorld_KeepsEveryAction()
    {
        _ = _worlds.Create("One", 7UL, allowCheats: false, GameMode.Survival);
        using SingleplayerWorldScene scene = new(_flow);
        SceneContext context = this.CreateContext(1280, 720);
        scene.Enter(context);
        scene.Update(context, 0.016);

        scene.List.Focus.Should().Be(WorldStop.List);
        scene.List.Footer.CreateStyle.Should().Be(MenuButtonStyle.Secondary);
        scene.List.Footer.PlayBounds.Width.Should().BeGreaterThan(0f);
        scene.List.Footer.OpenFolderBounds.Width.Should().BeGreaterThan(0f);
    }

    [Theory]
    [InlineData(1280, 720, "en")]
    [InlineData(1280, 720, "vi")]
    [InlineData(2560, 1440, "en")]
    [InlineData(2560, 1440, "vi")]
    public void WorldFooter_LayoutAtViewportAndLocale_FitsWithoutOverlapAndHasLocalizedLabels(int width, int height, string lang)
    {
        _ = GameText.Initialize(lang);
        _ = _worlds.Create("Layout World", 99UL);

        LocalWorldList list = new(_worlds);
        _ = list.Reload();
        WorldListPage page = new(_flow, list, new WorldDraft(), _ => { });

        _flow.Stage.Ui.Resize(width, height);
        int canvasW = _flow.Stage.Ui.CanvasWidth;
        int canvasH = _flow.Stage.Ui.CanvasHeight;

        _ = page.Layout(canvasW, page.BandTop, canvasH - page.BandInset);

        WorldFooter footer = page.Footer;
        RectangleF[] buttons =
        [
            footer.PlayBounds,
            footer.CreateBounds,
            footer.EditBounds,
            footer.DeleteBounds,
            footer.RecreateBounds,
            footer.BackupBounds,
            footer.OpenFolderBounds,
            footer.BackBounds,
        ];

        for (int i = 0; i < buttons.Length; i++)
        {
            RectangleF rect = buttons[i];
            rect.Width.Should().BeGreaterThan(0f);
            rect.Height.Should().BeGreaterThan(0f);
            rect.X.Should().BeGreaterThanOrEqualTo(0f);
            rect.Y.Should().BeGreaterThanOrEqualTo(0f);
            rect.Right.Should().BeLessThanOrEqualTo(canvasW);
            rect.Bottom.Should().BeLessThanOrEqualTo(canvasH);

            for (int j = i + 1; j < buttons.Length; j++)
            {
                rect.Intersects(buttons[j]).Should().BeFalse($"button {i} must not overlap button {j}");
            }
        }

        GameText.Get("singleplayer.backup").Should().Be(lang == "vi" ? "Sao lưu" : "Back Up");
        GameText.Get("singleplayer.open_folder").Should().Be(lang == "vi" ? "Mở thư mục" : "Open Folder");
    }

    private SceneContext CreateContext(int width, int height)
    {
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(width);
        window.Height.Returns(height);
        window.Input.Returns(_input);
        return new SceneContext(window, new Camera2D(width, height), _scenes);
    }

    private void PressOn(SingleplayerWorldScene scene, Key key)
    {
        bool[] pressed = new bool[512];
        pressed[(int)key] = true;
        _keyboard = new KeyboardSnapshot(pressed, new bool[512]);
        scene.Update(this.CreateContext(1280, 720), 0.016);
        _keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);
        scene.Update(this.CreateContext(1280, 720), 0.016);
    }

    private static Vector2 CenterOf(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
}
