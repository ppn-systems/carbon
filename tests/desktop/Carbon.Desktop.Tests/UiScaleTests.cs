// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Fonts.TrueType;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Ui.NineSlice;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;
using Carbon.Desktop.Ui.Menu;
using Carbon.Graphics.Scenes.Transitions;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Configuration.Ini;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The UI scale for 1080p and up (docs/art/menu-ui.md rule 21): the scale picked from the window, the font re-baked only
/// when it changes, clicks mapped from window pixels to canvas units, every menu fitting its canvas, and text laying out
/// the same at every scale.
/// </summary>
[Collection("GameText")]
public sealed class UiScaleTests : IDisposable
{
    private readonly IInputState _input = Substitute.For<IInputState>();
    private readonly ISceneDirector _scenes = Substitute.For<ISceneDirector>();
    private readonly IGameWindow _window = Substitute.For<IGameWindow>();
    private readonly IWorldSession _session = Substitute.For<IWorldSession>();
    private readonly List<IScene> _changes = [];
    private readonly List<IDisposable> _owned = [];
    private readonly SceneContext _context;
    private MouseSnapshot _mouse = new(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);

    public UiScaleTests()
    {
        _input.Keyboard.Returns(new KeyboardSnapshot(new bool[512], new bool[512]));
        _input.Mouse.Returns(_ => _mouse);
        _window.Input.Returns(_input);
        this.Resize(1920, 1080);
        _session.ListCharactersAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<CharacterRosterEntry>>([]));
        _session.CheckProfileStatusAsync(Arg.Any<string>(), Arg.Any<ushort>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new Carbon.Desktop.Abstractions.Identity.ProfileStatusOutcome(true, Carbon.Contracts.Identity.ProfileAvailability.Available)));
        _session.Races.Returns(TestRaces.Synced());
        _scenes.When(m => m.ChangeScene(Arg.Any<IScene>(), Arg.Any<SceneTransitionPayload?>(), Arg.Any<float>()))
            .Do(call => _changes.Add(call.Arg<IScene>()));
        _context = new SceneContext(_window, new Camera2D(1920f, 1080f), _scenes);
    }

    public void Dispose()
    {
        foreach (IScene scene in _changes)
        {
            scene.Dispose();
        }

        foreach (IDisposable owned in _owned)
        {
            owned.Dispose();
        }

        _scenes.Dispose();
        _window.Dispose();
        _session.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Theory]
    [InlineData(1280, 720, 1f)]
    [InlineData(1366, 768, 1f)]
    [InlineData(1600, 900, 1.25f)]
    [InlineData(1920, 1080, 1.5f)]
    [InlineData(1920, 1200, 1.5f)]
    [InlineData(2560, 1440, 2f)]
    [InlineData(3840, 2160, 2f)]
    [InlineData(1024, 600, 1f)]
    [InlineData(1440, 1080, 1f)]
    public void UiScaleFit_PicksTheLargestPresetWhoseCanvasFitsTheWindow(int width, int height, float expected) =>
        UiScale.Fit(width, height).Should().Be(expected);

    [Theory]
    [InlineData(null, 1.5f)]
    [InlineData(1f, 1f)]
    [InlineData(1.25f, 1.25f)]
    [InlineData(2f, 1.5f)]
    public void UiScaleResolve_AtFullHd_HonoursAChoiceThatFitsAndCapsOneThatDoesNot(float? choice, float expected) =>
        UiScale.Resolve(choice, 1920, 1080).Should().Be(expected, "a choice the window cannot fit would cut the menus off");

    [Theory]
    [InlineData("auto", null)]
    [InlineData("1.25", 1.25f)]
    [InlineData("2", 2f)]
    [InlineData("1.3", null)]
    [InlineData("huge", null)]
    public void UiSettings_UiScale_RoundTripsAndFallsBackToAuto(string written, float? expected)
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-ui-scale-{Guid.NewGuid():N}.ini");
        try
        {
            File.WriteAllText(path, $"[display]\nui_scale = {written}\n");
            UiSettings loaded = UiSettings.LoadOrDefault(path);
            loaded.UiScaleChoice.Should().Be(expected);

            loaded.UiScaleChoice = 1.5f;
            loaded.Save(path);
            UiSettings.LoadOrDefault(path).UiScaleChoice.Should().Be(1.5f);
            File.ReadAllText(path).Should().Contain("ui_scale = 1.5");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void StartScene_AtFullHd_MapsAClickFromWindowPixelsToTheButtonUnderIt()
    {
        StartScene start = this.Own(new StartScene(this.Flow()));
        start.Enter(_context);
        start.Update(_context, 0.016);
        start.UiScale.Should().Be(1.5f);
        RectangleF multiplayer = start.ButtonBounds(StartMenuAction.Multiplayer);
        Vector2 multiplayerCentre = new(multiplayer.X + (multiplayer.Width * 0.5f), multiplayer.Y + (multiplayer.Height * 0.5f));

        // Where the Multiplayer button would be without the scale lies over nothing (or another control) on screen.
        this.Click(multiplayerCentre);
        start.Update(_context, 0.016);
        _changes.Should().NotContain(scene => scene is ServerSelectScene, "window pixels are not canvas units");

        this.Click(multiplayerCentre * 1.5f);
        start.Update(_context, 0.016);
        _changes.Should().ContainSingle(scene => scene is ServerSelectScene, "the click lands on Multiplayer as drawn at 1.5x");
    }

    [Fact]
    public void ProfileScene_AtFullHd_MapsAClickToTheTurnButtonAsDrawn()
    {
        ProfileScene scene = this.Own(new ProfileScene(this.Flow()));
        scene.Enter(_context);
        scene.Update(_context, 0.016);
        scene.UiScale.Should().Be(1.5f);
        int before = scene.TurnIndex;
        RectangleF turnRight = scene.TurnRightButtonBounds;
        Vector2 turnCentre = new(turnRight.X + (turnRight.Width * 0.5f), turnRight.Y + (turnRight.Height * 0.5f));

        this.Click(turnCentre * 1.5f);
        scene.Update(_context, 0.016);

        scene.TurnIndex.Should().NotBe(before, "the click lands on the turn button as drawn at 1.5x");
    }

    public static TheoryData<string, int, int, float> Screens()
    {
        TheoryData<string, int, int, float> data = [];
        foreach (string screen in new[] { "start", "singleplayer", "language", "options", "mods", "server_join", "server", "profile" })
        {
            data.Add(screen, 1280, 720, 1f);
            data.Add(screen, 1920, 1080, 1.5f);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void EveryMenu_FitsItsCanvas(string screen, int width, int height, float scale)
    {
        this.Resize(width, height);
        MenuFlow flow = this.Flow();
        (float uiScale, RectangleF panel) = screen switch
        {
            "profile" => this.Settle(new ProfileScene(flow), s => (s.UiScale, s.PanelBounds)),
            "start" => this.Settle(new StartScene(flow), s => (s.UiScale, s.PanelBounds)),
            "singleplayer" => this.Settle(new SingleplayerWorldScene(flow), s => (s.UiScale, s.PanelBounds)),
            "language" => this.Settle(new LanguageScene(flow), s => (s.UiScale, s.PanelBounds)),
            "options" => this.Settle(new MenuSettingsScene(flow), s => (s.UiScale, s.PanelBounds)),
            "mods" => this.Settle(new ModsScene(flow), s => (s.UiScale, s.PanelBounds)),
            "server_join" => this.Settle(new ServerJoinScene(flow), s => (s.UiScale, s.PanelBounds)),
            _ => this.Settle(new ServerSelectScene(flow), s => (s.UiScale, s.PanelBounds)),
        };

        uiScale.Should().Be(scale);
        float canvasWidth = width / scale;
        float canvasHeight = height / scale;
        canvasWidth.Should().Be(1280f, "both windows leave the 1280x720 canvas the menus are designed for");
        canvasHeight.Should().Be(720f);
        panel.Width.Should().BePositive();
        panel.X.Should().BeGreaterThanOrEqualTo(0f);
        panel.Y.Should().BeGreaterThanOrEqualTo(0f);
        panel.Right.Should().BeLessThanOrEqualTo(canvasWidth);
        (panel.X + (panel.Width * 0.5f)).Should().BeApproximately(canvasWidth * 0.5f, 1f, "the panel is centred on the canvas, not on the window");
        panel.Bottom.Should().BeLessThanOrEqualTo(canvasHeight - 36f, "the footer hint line sits under the panel");
    }

    [Fact]
    public void MenuScene_SteadyFrames_NeverRebakeTheFont_AndAResizeRebakesOnce()
    {
        ServerJoinScene join = this.Own(new ServerJoinScene(this.Flow()));
        ScaledFontCache fonts = this.Own(new ScaledFontCache(FakeFont));
        join.UseFonts(() => fonts, 1920, 1080);
        join.Enter(_context);
        for (int frame = 0; frame < 30; frame++)
        {
            join.Update(_context, 0.016);
        }

        fonts.BakeCount.Should().Be(1, "the font is baked when the screen loads, never per frame");
        fonts.Scale.Should().Be(1.5f);

        this.Resize(2560, 1440);
        join.Update(_context, 0.016);
        join.Update(_context, 0.016);
        fonts.BakeCount.Should().Be(2, "a new scale re-bakes once");
        fonts.Scale.Should().Be(2f);
    }

    [Fact]
    public void ScaledFontCache_SteadyFrame_AllocatesNothing()
    {
        using ScaledFontCache fonts = new(FakeFont);
        _ = fonts.Get(1.5f);

        AllocationResult window = AllocationProbe.Measure(1000, warmupIterations: 1000, i =>
        {
            float scale = UiScale.Resolve(null, 1920, 1080);
            _ = fonts.Get(scale);
        });

        window.Bytes.Should().Be(0, window.ToString());
        fonts.BakeCount.Should().Be(1);
    }

    [Fact]
    public void MenuScene_ReadsTheChoiceOncePerScreen()
    {
        int reads = 0;
        MenuFlow flow = this.Flow(() =>
        {
            reads++;
            return 1.25f;
        });
        ServerJoinScene join = this.Own(new ServerJoinScene(flow));
        ScaledFontCache cache = this.Own(new ScaledFontCache(FakeFont));
        join.UseFonts(() => cache, 1920, 1080);
        join.Enter(_context);
        join.Update(_context, 0.016);
        join.Update(_context, 0.016);

        join.UiScale.Should().Be(1.25f, "the player's choice beats Auto");
        reads.Should().Be(1, "settings.ini is read when the screen loads, not every frame");
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryString_LaysOutAtEveryScaleAsItDoesAtOne(string code)
    {
        LocaleInfo locale = FindLocale(code);
        string fontsDirectory = GameFontLoader.TryFindFontsDirectory() ?? throw new InvalidOperationException("resources/fonts not found");
        List<FontFaceSource> faces = GameFontLoader.LoadFaces(locale, fontsDirectory);
        faces.Should().NotBeEmpty();
        using BitmapFont baseline = Bake(faces, 1f);
        IReadOnlyList<IniEntry> strings = IniDocument.Load(Path.Combine(Path.GetDirectoryName(fontsDirectory)!, "localization", code + ".ini")).Entries;
        strings.Count.Should().BeGreaterThan(500);

        foreach (float scale in UiScale.Presets)
        {
            using BitmapFont scaled = Bake(faces, scale);
            scaled.TexelsPerUnit.Should().Be(scale);
            scaled.LineHeight.Should().BeApproximately(baseline.LineHeight, 1f);
            foreach (IniEntry entry in strings)
            {
                float expected = baseline.MeasureString(entry.Value, TextLayoutOptions.Default, 1f).Width;
                float actual = scaled.MeasureString(entry.Value, TextLayoutOptions.Default, 1f).Width;
                actual.Should().BeApproximately(expected, 0.05f, $"'{entry.FullKey}' must fit wherever it fits at 1x (scale {scale})");
            }
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void ForgeLabels_WrapOrShrinkWithoutCutting(string code)
    {
        LocaleInfo locale = FindLocale(code);
        string fontsDirectory = GameFontLoader.TryFindFontsDirectory()!;
        using BitmapFont font = Bake(GameFontLoader.LoadFaces(locale, fontsDirectory), 1f);
        IniDocument strings = IniDocument.Load(Path.Combine(Path.GetDirectoryName(fontsDirectory)!, "localization", code + ".ini"));

        foreach (string key in new[] { "forge.risk.break", "forge.risk.drop", "forge.risk.safe" })
        {
            strings.TryGetValue(key, out string text).Should().BeTrue(key);
            // The info column, and a column narrow enough that every label has to wrap.
            foreach (float width in new[] { ForgeAnvilLayout.InfoWidth, font.MeasureString(text, TextLayoutOptions.Default, 1f).Width * 0.7f })
            {
                int split = ForgeAnvilModalWidget.WrapPoint(font, text, width);
                font.MeasureString(text.AsSpan(0, split), TextLayoutOptions.Default, 1f).Width.Should().BeLessThanOrEqualTo(width, key);
                if (split < text.Length)
                {
                    font.MeasureString(text.AsSpan(split + 1), TextLayoutOptions.Default, 1f).Width.Should().BeLessThanOrEqualTo(width, key + " second line");
                }
            }
        }

        // The "no scroll" protection button (two scrolls in enhancement.json): its label shrinks to fit instead of being cut.
        strings.TryGetValue("forge.scroll.none", out string none).Should().BeTrue();
        float available = ForgeAnvilLayout.GetProtectionRect(0f, 0f, -1, 2).Width - 8f;
        float noneWidth = font.MeasureString(none, TextLayoutOptions.Default, 1f).Width;
        (noneWidth * ForgeAnvilModalWidget.LabelScale(noneWidth, available)).Should().BeLessThanOrEqualTo(available + 0.01f, "forge.scroll.none");
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void SettingsUiScaleButtons_FitTheirLabels(string code)
    {
        LocaleInfo locale = FindLocale(code);
        string fontsDirectory = GameFontLoader.TryFindFontsDirectory()!;
        using BitmapFont font = Bake(GameFontLoader.LoadFaces(locale, fontsDirectory), 1f);
        IniDocument strings = IniDocument.Load(Path.Combine(Path.GetDirectoryName(fontsDirectory)!, "localization", code + ".ini"));

        // Every row of the Options and Audio pages; a yes or no row has its check box instead of a value.
        (string LabelKey, string[] ValueKeys)[] options =
        [
            ("settings.show_minimap", []),
            ("settings.show_combat_numbers", []),
            ("combat_feel.screen_shake", []),
            ("combat_feel.reduce_flashes", []),
            ("combat_feel.reduce_motion", []),
            ("settings.pixel_art", []),
            ("settings.show_realm_titles", []),
            ("settings.vsync", []),
            ("singleplayer.field.allow_cheats", []),
            ("settings.camera_zoom", ["settings.zoom.wide", "settings.zoom.standard", "settings.zoom.close"]),
            ("settings.graphics_quality", ["settings.quality.low", "settings.quality.medium", "settings.quality.high"]),
            ("settings.ui_scale", ["settings.ui_scale.auto", "settings.ui_scale.x1", "settings.ui_scale.x1_25", "settings.ui_scale.x1_5", "settings.ui_scale.x2"]),
            ("settings.pixel_scale", ["settings.ui_scale.auto"]),
            ("settings.window_mode", ["settings.window_mode.windowed", "settings.window_mode.borderless", "settings.window_mode.fullscreen"]),
            ("settings.frame_cap", ["settings.frame_cap.unlimited"]),
            ("settings.game_mode", ["gamemode.survival", "gamemode.creative"]),
            ("settings.audio.music", []),
            ("settings.audio.mute_all", []),
            ("settings.audio.mute_unfocused", []),
            ("settings.audio.combat_music", []),
            ("settings.audio.device", ["settings.audio.device_default"]),
        ];

        RectangleF row = SettingsModalLayout.GetDisplayOptionRect(0f, 0f, 0);
        float chrome = (2f * UiMetrics.CardInset) + UiMetrics.Space2;
        foreach ((string labelKey, string[] valueKeys) in options)
        {
            strings.TryGetValue(labelKey, out string label).Should().BeTrue(labelKey);
            float labelW = font.MeasureString(label, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
            float end = UiCheckBox.BoxSide;
            foreach (string valueKey in valueKeys)
            {
                strings.TryGetValue(valueKey, out string value).Should().BeTrue(valueKey);
                end = Math.Max(end, font.MeasureString(value, TextLayoutOptions.Default, UiMetrics.BodyScale).Width);
            }

            (labelW + end + chrome).Should().BeLessThanOrEqualTo(row.Width, $"'{label}' and its value must fit the row in {code}");
        }

        string[] scaleKeys = ["settings.ui_scale.auto", "settings.ui_scale.x1", "settings.ui_scale.x1_25", "settings.ui_scale.x1_5", "settings.ui_scale.x2"];
        float? choice = null;
        for (int i = 0; i < scaleKeys.Length; i++)
        {
            SettingsOptionLabels.UiScaleLabelKey(choice).Should().Be(scaleKeys[i]);
            choice = UiSettings.NextUiScaleChoice(choice);
        }

        choice.Should().BeNull("cycling UI scale wraps back to Auto");
        RectangleF leftTile = SettingsModalLayout.GetOptionButtonRect(0f, 0f, 3, 0);
        RectangleF rightTile = SettingsModalLayout.GetOptionButtonRect(0f, 0f, 3, 1);
        rightTile.X.Should().BeGreaterThanOrEqualTo(leftTile.Right + UiMetrics.WindowCardGap);
    }

    [Fact]
    public void SettingsModalWidget_MinecraftHierarchy_RoutesPagesDoneEscapeAndReturnToTitle()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"carbon-modal-test-{Guid.NewGuid():N}.ini");
        try
        {
            SettingsModalWidget modal = new();
            UiSettings settings = UiSettings.LoadOrDefault(tempPath);

            modal.HandleEscape().Should().BeFalse("Game Menu closes directly on Esc");

            modal.SelectTab(SettingsPage.Menu);
            modal.HandleClick(CenterOf(SettingsModalWidget.GetMenuBackToGameRectForTesting(1280, 720)), settings, 1280, 720)
                .Should().Be(SettingsModalAction.Resume);

            modal.HandleClick(CenterOf(SettingsModalWidget.GetMenuReturnToTitleRectForTesting(1280, 720)), settings, 1280, 720)
                .Should().Be(SettingsModalAction.ReturnToTitle);

            modal.HandleClick(CenterOf(SettingsModalWidget.GetMenuOptionsRectForTesting(1280, 720)), settings, 1280, 720)
                .Should().Be(SettingsModalAction.SettingChanged);
            modal.HandleClick(CenterOf(SettingsModalWidget.GetDoneButtonRectForTesting(1280, 720, controlsPage: false)), settings, 1280, 720)
                .Should().Be(SettingsModalAction.SettingChanged);
            modal.HandleEscape().Should().BeFalse("Done returned from Options to Game Menu");

            modal.HandleClick(CenterOf(SettingsModalWidget.GetMenuControlsRectForTesting(1280, 720)), settings, 1280, 720)
                .Should().Be(SettingsModalAction.SettingChanged);
            modal.HandleEscape().Should().BeTrue("Esc returns from Controls back to Game Menu");
            string beforeLang = GameText.Current.Language;
            modal.HandleClick(CenterOf(SettingsModalWidget.GetMenuLanguageRectForTesting(1280, 720)), settings, 1280, 720)
                .Should().Be(SettingsModalAction.SettingChanged);
            GameText.Current.Language.Should().NotBe(beforeLang);
            _ = GameText.Current.SetLanguage(beforeLang);
            settings.Language = beforeLang;
            settings.Save();
            modal.HandleEscape().Should().BeFalse("second Esc closes Game Menu");
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private static Vector2 CenterOf(in RectangleF rect) =>
        new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    [Theory]
    [InlineData(1f, 1f)]
    [InlineData(1.25f, 0.8f)]
    [InlineData(1.5f, 1f / 1.5f)]
    [InlineData(2f, 1f)]
    public void CarbonUiSkinCorners_DrawAWholeNumberOfScreenPixelsPerTexel(float scale, float cornerScale)
    {
        NineSliceUiSkin.CornerScale(scale).Should().BeApproximately(cornerScale, 1e-6f);
        (NineSliceUiSkin.CornerScale(scale) * scale % 1f).Should().BeApproximately(0f, 1e-5f);

        RectangleF bounds = new(100.3f, 50.45f, 200.2f, 40.1f);
        RectangleF snapped = NineSliceUiSkin.SnapToPixels(in bounds, scale);
        if (scale == 1f)
        {
            snapped.Should().Be(bounds, "at 1x panels draw exactly where they always did");
        }
        else
        {
            foreach (float edge in new[] { snapped.X, snapped.Y, snapped.Right, snapped.Bottom })
            {
                float pixels = edge * scale;
                pixels.Should().BeApproximately(MathF.Round(pixels), 1e-3f, "every panel edge falls on a screen pixel");
            }
        }

        NineSliceGrid grid = NineSliceGrid.Create(new RectangleF(0f, 0f, 30f, 30f), new NineSliceMargins(10f), snapped, NineSliceUiSkin.CornerScale(scale));
        (grid.DestTopLeft.Width * scale).Should().BeApproximately(10f * MathF.Max(1f, MathF.Floor(scale)), 1e-3f);
    }

    private static BitmapFont FakeFont(float scale) =>
        new("fake", new BitmapFontAtlas(Substitute.For<ITexture>(), scale), new FontMetrics(20f, 20f, 16f, 8f));

    private static BitmapFont Bake(IReadOnlyList<FontFaceSource> faces, float scale) =>
        TrueTypeFontLoader.CreateFont(TrueTypeFontLoader.RasterizeAtScale("test", faces, UnicodeGlyphRanges.LatinFull, scale), Substitute.For<ITexture>(), scale);

    private static LocaleInfo FindLocale(string code)
    {
        foreach (LocaleInfo locale in GameText.Current.Locales)
        {
            if (string.Equals(locale.Code, code, StringComparison.Ordinal))
            {
                return locale;
            }
        }

        throw new InvalidOperationException($"locale {code} missing");
    }

    private MenuFlow Flow(Func<float?>? readChoice = null) =>
        this.Own(new MenuFlow(_session, new DesktopOptions(), new Camera2D(1280f, 720f), Substitute.For<IRememberedAccountStore>(), ServerDirectory.FromIni(null, "127.0.0.1", 7777), new SilentProbe(), readChoice, loadProfileSettings: static () => new UiSettings()));

    private (float Scale, RectangleF Panel) Settle<TScene>(TScene scene, Func<TScene, (float, RectangleF)> read)
        where TScene : GameScene
    {
        this.Own(scene);
        scene.Enter(_context);
        scene.Update(_context, 0.016);
        return read(scene);
    }

    private TScene Own<TScene>(TScene scene)
        where TScene : IDisposable
    {
        _owned.Add(scene);
        return scene;
    }

    private void Resize(int width, int height)
    {
        _window.Width.Returns(width);
        _window.Height.Returns(height);
    }

    private sealed class SilentProbe : IServerProbe
    {
        public Task<TimeSpan?> ProbeAsync(GameServer server, CancellationToken ct) => new TaskCompletionSource<TimeSpan?>().Task;
    }

    private void Click(Vector2 at)
    {
        bool[] down = new bool[8];
        down[(int)MouseButton.Left] = true;
        _mouse = new MouseSnapshot(at, at, Vector2.Zero, down, new bool[8]);
    }
}
