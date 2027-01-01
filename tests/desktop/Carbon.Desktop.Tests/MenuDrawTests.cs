// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Configuration.Servers;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.Singleplayer.Storage;
using Carbon.App.Hud.Settings;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Menu.Widgets.Emblems;
using Carbon.App.Ui.Skin;
using Carbon.Configuration.Ini;
using Carbon.App.Menu;
using Carbon.App.Menu.ModPacks;
using Carbon.App.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Every mode of the menu lists draws: the list, the empty list, the form and the delete question.</summary>
[Collection("GameText")]
public sealed class MenuDrawTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-draw-{Guid.NewGuid():N}");
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly IInputState _input = Substitute.For<IInputState>();
    private readonly ISceneDirector _scenes = Substitute.For<ISceneDirector>();
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _geometry;
    private readonly NineSliceUiSkin _skin;
    private readonly Texture2D _texture;
    private readonly SceneContext _context;
    private readonly FileLocalWorldStore _worlds;
    private MouseSnapshot _mouse = new(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);
    private KeyboardSnapshot _keyboard = new(new bool[512], new bool[512]);

    public MenuDrawTests()
    {
        _ = GameText.Initialize("en");
        _sprites = new SpriteBatch(_device);
        _geometry = new GeometryBatch(_device);
        _skin = NineSliceUiSkin.Load(_device, TestMachine.Resources);
        _texture = new Texture2D(_device.Gl, _device.StateCache, 16, 16);
        _worlds = new FileLocalWorldStore(Path.Combine(_dir, "worlds"));
        _input.Keyboard.Returns(_ => _keyboard);
        _input.Mouse.Returns(_ => _mouse);
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(Width);
        window.Height.Returns(Height);
        window.Input.Returns(_input);
        window.Device.Returns(_device);
        _context = new SceneContext(window, new Camera2D(Width, Height), _scenes);
    }

    public void Dispose()
    {
        _texture.Dispose();
        _skin.Dispose();
        _geometry.Dispose();
        _sprites.Dispose();
        _device.Dispose();
        _scenes.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(12)]
    public void ServerBrowser_DrawsTheListTheFormsAndTheDeleteQuestion(int servers)
    {
        using MenuFlow flow = this.Flow(servers);
        flow.Entrance.Target.SelectedServer = flow.Servers.Directory.Servers[^1];
        using ServerSelectScene scene = new(flow);
        this.Show(scene);

        this.Click(scene.DeleteButtonBounds);
        this.Frame(scene);
        scene.IsConfirmingDelete.Should().BeTrue();
        this.Frame(scene);

        this.Press(Key.Escape);
        this.Frame(scene);
        scene.EnterAddMode();
        this.Frame(scene);
        scene.EnterEditMode(flow.Entrance.Target.SelectedServer);
        this.Frame(scene);
        scene.EnterDirectConnectMode();
        this.Frame(scene);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    public void WorldBrowser_DrawsTheListTheFormsAndTheDeleteQuestion(int worlds)
    {
        for (int i = 0; i < worlds; i++)
        {
            _ = _worlds.Create($"World {i}", (ulong)i);
        }

        using MenuFlow flow = this.Flow(1);
        using SingleplayerWorldScene scene = new(flow);
        this.Show(scene);

        if (worlds > 0)
        {
            this.Click(scene.DeleteButtonBounds);
            this.Frame(scene);
            scene.IsConfirmingDelete.Should().BeTrue();
            this.Frame(scene);
            this.Press(Key.Escape);
            this.Frame(scene);
            scene.OpenEditMode(scene.Worlds[0]);
            this.Frame(scene);
        }

        scene.OpenCreateMode();
        this.Frame(scene);
    }

    [Theory]
    [InlineData("")]
    [InlineData("nothing matches this")]
    public void LanguageList_Draws(string search)
    {
        ArgumentNullException.ThrowIfNull(search);
        using MenuFlow flow = this.Flow(1);
        using LanguageScene scene = new(flow);
        this.Show(scene);

        scene.Page.SearchField.Text = search;
        this.Frame(scene);

        scene.Page.Selection.Listed.Count.Should().Be(search.Length == 0 ? GameText.Current.Locales.Count : 0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    public void ModsScreen_Draws(int packs)
    {
        this.Packs(packs);
        using MenuFlow flow = this.Flow(1);
        using ModsScene scene = new(flow);

        this.Show(scene);

        scene.Page.Board.Packs.Available.Count.Should().Be(packs);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    public void PauseMenuPackPage_Draws(int packs)
    {
        this.Packs(packs);
        using BitmapFont font = this.Font(1f);
        using ModPackIconCache icons = new();
        SettingsModalWidget widget = new(new UiSettingsStore());
        new ModChoiceStore(new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ModsDirectory = Path.Combine(_dir, "mods") }, Substitute.For<IWorldSession>(), Substitute.For<IWorldSession>(), static () => { }).Load(widget.Mods.Choice);
        widget.SelectTab(SettingsPage.Mods);
        SettingsModalContext context = new(InWorld: true);
        Vector2 mouse = new(400f, 260f);

        _sprites.Begin(DepthSortMode.Immediate);
        widget.DrawSkin(_sprites, _skin, Width, Height, mouse, context, icons, _device);
        _sprites.End();
        _geometry.Begin(Matrix4x4.Identity);
        widget.DrawGeometry(_geometry, font, Width, Height, mouse, context, icons, _device);
        _geometry.End();
        _sprites.Begin(DepthSortMode.Immediate);
        widget.DrawText(_sprites, font, Width, Height, context);
        _sprites.End();

        widget.CurrentPage.Should().Be(SettingsPage.Mods);
    }

    private void Packs(int count)
    {
        string mods = Path.Combine(_dir, "mods");
        _ = Directory.CreateDirectory(mods);
        for (int i = 0; i < count; i++)
        {
            string root = Path.Combine(mods, $"pack{i}");
            _ = Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "mod.json"), $$"""{"id":"pack{{i}}","name":"Pack {{i}}","version":"1.0.0","enabled":false}""");
        }
    }

    private MenuFlow Flow(int servers)
    {
        string ini = string.Empty;
        for (int i = 0; i < servers; i++)
        {
            ini += $"[server.s{i}]\nname = Realm {i}\nhost = 10.0.0.{i + 1}\nport = 57207\n";
        }

        FileUserServerStore store = new(Path.Combine(_dir, "user_servers.ini"));
        ServerDirectory directory = ServerDirectory.FromIni(IniDocument.Parse(ini), "10.0.0.1", 57207, store.Load(), store);
        _ = directory.AddUserServer("Mine", "10.9.9.9", 57207);
        return new MenuFlowBuilder
        {
            Session = QuietWorld.For<IWorldSession>(),
            Options = new DesktopOptions(TestMachine.Paths(), TestMachine.Resources) { Paths = new(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ModsDirectory = Path.Combine(_dir, "mods") }, View = new() { MenuMotion = false } },
            Camera = new Camera2D(Width, Height),
            Accounts = Substitute.For<IRememberedAccountStore>(),
            Servers = directory,
            Probe = Substitute.For<IServerProbe>(),
            Worlds = _worlds,
            Files = SettingsFiles.With(static files => files.Settings.Settings.General.Language = "en"),
        }.Build();
    }

    private BitmapFont Font(float scale)
    {
        BitmapFontAtlas atlas = new(_texture, scale);
        for (char c = ' '; c <= '~'; c++)
        {
            atlas.AddGlyph(new FontGlyph(c, new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        }

        return new BitmapFont("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
    }

    // The fonts go in first, so loading the scene bakes none.
    private void Show(MenuScene scene)
    {
        scene.Screen.UseFonts(() => new ScaledFontCache(this.Font), Width, Height);
        scene.Load(_context);
        scene.Enter(_context);
        this.Frame(scene);
    }

    private void Frame(MenuScene scene)
    {
        scene.Update(_context, 0.5);
        scene.Render(_context, _sprites, 0.5);
        _keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);
        _mouse = new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);
    }

    private void Press(Key key)
    {
        bool[] keys = new bool[512];
        keys[(int)key] = true;
        _keyboard = new KeyboardSnapshot(keys, new bool[512]);
    }

    private void Click(RectangleF at)
    {
        bool[] down = new bool[8];
        down[(int)MouseButton.Left] = true;
        Vector2 centre = new(at.X + (at.Width * 0.5f), at.Y + (at.Height * 0.5f));
        _mouse = new MouseSnapshot(centre, centre, Vector2.Zero, down, new bool[8]);
    }
}
