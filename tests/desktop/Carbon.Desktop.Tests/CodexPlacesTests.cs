// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Codex;
using Carbon.App.Hud.Codex.Compendium;
using Carbon.App.Hud.Codex.Places;
using Carbon.App.Hud.Codex.Scenery;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Minimap.Exploration;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.World.Ruins;
using Carbon.Desktop.Tests.Fakes;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Networking.Session;
using Carbon.App.Ui.Controls.Text;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.App.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.Windowing.Input;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The biomes and the built places of the codex: every one has its words and its picture, and all are reached (prompt 452).</summary>
[Collection(GameTextGroup.Name)]
public sealed class CodexPlacesTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private static readonly string[] s_parts = ["name", "about", "where", "do", "get", "beware"];

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _geometry;
    private readonly NineSliceUiSkin _skin;
    private readonly MultiplayerSession _world = new(new ServerOptions(), TestMachine.Paths());
    private readonly ILocalizer _previous = GameText.Current;
    private readonly ExploredMap _map = new(string.Empty);
    private readonly IVectorArtLibrary _art = VectorArtLibrary.LoadOrDefault(TestMachine.Resources)!;

    public CodexPlacesTests()
    {
        _sprites = new SpriteBatch(_device);
        _geometry = new GeometryBatch(_device);
        _skin = NineSliceUiSkin.Load(_device, TestMachine.Resources);
    }

    public void Dispose()
    {
        GameText.Current = _previous;
        _skin.Dispose();
        _geometry.Dispose();
        _sprites.Dispose();
        _device.Dispose();
        _world.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryBiomeAndPlace_HasAllItsWords(string code)
    {
        Localizer words = Words(code);

        // The table of the language itself: a lookup would answer in English for a line this one lacks.
        IReadOnlyDictionary<string, string> own = LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!).GetTable(code);
        List<string> keys = [.. Enum.GetValues<BiomeKind>().Select(CodexAtlasPage.AboutKey)];
        keys.AddRange(CodexPlaces.All.SelectMany(static p => s_parts.Select(part => p.Key + "." + part)));

        foreach (string key in keys)
        {
            own.ContainsKey(key).Should().BeTrue($"{code} says {key}");
        }

        foreach (CodexPlace place in CodexPlaces.All)
        {
            foreach (string part in s_parts)
            {
                words.Format(place.Key + "." + part, place.Numbers).Should().NotContain("{", "every number and key is filled in");
            }
        }
    }

    [Fact]
    public void EveryPlaceTheGameKnows_HasAnEntry()
    {
        MapLandmarkKind[] kept = [.. CodexPlaces.All.SelectMany(static p => p.Marks).Distinct()];

        kept.Order().Should().Equal(Enum.GetValues<MapLandmarkKind>().Where(static k => k != MapLandmarkKind.None).Order());
        CodexPlaces.All.Where(static p => p.Mine is not null).Select(static p => p.Mine!.Value).Should().Equal(Enum.GetValues<MineKind>());
        CodexPlaces.All.Where(static p => p.Outpost is not null).Select(static p => p.Outpost!.Value).Should().Equal(Enum.GetValues<OutpostKind>());
        CodexPlaces.All.Select(static p => p.Id).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void EveryPicture_IsDrawnFromArtThatExists()
    {
        IEnumerable<CodexScene> scenes = CodexPlaces.All.Select(static p => p.Scene)
            .Concat(Enum.GetValues<BiomeKind>().Select(CodexBiomeScenes.Of));

        foreach (CodexScene scene in scenes)
        {
            foreach (CodexStamp stamp in scene.Stamps)
            {
                bool drawn = stamp.Npc != 0 ? _art.TryGetNpc(stamp.Npc, out _)
                    : stamp.Prop != MapPropKind.None ? _art.TryGetProp((byte)stamp.Prop, out _)
                    : _art.TryGetStructure((byte)stamp.Structure, out _) || RuinPiecePainter.TryKind(stamp.Structure, out _);
                drawn.Should().BeTrue($"{stamp} of {scene.Ground} has art");
            }

            CodexScenePainter.TryMeasure(_art, scene, out _, out _).Should().Be(scene.Stamps.Length > 0);
        }
    }

    // A tall piece of the ruins is painted in cells over its footing, so its page has more on it with a canvas than without.
    [Theory]
    [InlineData("left_home")]
    [InlineData("miners_camp")]
    [InlineData("root_temple")]
    public void APageOfARuin_ShowsItsTallPieces(string id)
    {
        CodexScene scene = Place(id).Scene;
        RectangleF box = new(0f, 0f, 380f, 260f);
        GeometryCellCanvas cells = new(_geometry);

        int Vertices(GeometryCellCanvas? canvas)
        {
            _geometry.Begin();
            CodexScenePainter.Draw(_geometry, _art, scene, in box, dim: false, canvas);
            int count = BatchContents.VertexCount(_geometry);
            _geometry.End();
            return count;
        }

        scene.Stamps.Any(s => RuinPiecePainter.TryKind(s.Structure, out _)).Should().BeTrue();
        Vertices(cells).Should().BeGreaterThan(Vertices(null) + 400);
    }

    [Fact]
    public void AKindTheMapKeeps_SaysHowManyWereFound()
    {
        CodexPlacesPage page = new(_map.Chunks);
        CodexPlace inn = Place("inn");
        page.Found(inn).Should().Be(0);

        _ = _map.Chunks.Mark(1, 1, MapLandmarkKind.Inn);
        _ = _map.Chunks.Mark(9, 9, MapLandmarkKind.Inn);
        _ = _map.Chunks.Mark(5, 5, MapLandmarkKind.OutpostHeld);

        page.Found(inn).Should().Be(2);
        page.Found(Place("lighthouse")).Should().Be(0);
        page.Found(Place("gnoll_camp")).Should().Be(0, "the map does not keep which outpost it saw");
    }

    [Fact]
    public void Tab_IsWalkedWithTheKeyboardAndTheMouse()
    {
        CodexModalWidget codex = this.Codex();
        CodexModalState state = new() { ActiveTab = CodexModalTab.Places };
        FocusTargets targets = new();
        codex.CollectFocus(targets, state, Width, Height);

        HashSet<int> chosen = [];
        for (int i = CodexModalLayout.Tabs; i < targets.Count - 1; i++)
        {
            // A press of Enter on a stop is a click in its middle; the mouse reaches the same places.
            codex.HandleClick(WindowRecordStage.Middle(targets[i]), state, Width, Height).Should().BeTrue();
            _ = chosen.Add(state.SelectedPlaceIndex);
        }

        chosen.Should().BeEquivalentTo(Enumerable.Range(0, CodexPlaces.All.Length), "every place shows at once on the canvas");
        state.ActiveTab.Should().Be(CodexModalTab.Places);
        codex.HandleClick(WindowRecordStage.Middle(CodexModalLayout.Compute(Width, Height).TabRect(CodexModalTab.Biomes)), state, Width, Height);
        state.ActiveTab.Should().Be(CodexModalTab.Biomes);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void TheLongestPage_FitsOrScrollsToItsLastLine(string code)
    {
        using BitmapFont font = this.Bake(code);
        using GameFontSet fonts = new(font);
        CodexModalWidget codex = this.Codex();
        CodexModalState state = new() { ActiveTab = CodexModalTab.Places };
        RectangleF room = new CodexPlacesLayout(CodexModalLayout.Compute(Width, Height)).Text;

        for (int i = 0; i < CodexPlaces.All.Length; i++)
        {
            state.SelectedPlaceIndex = i;
            this.Draw(codex, state, fonts);
            int lines = codex.Places.Prose.Count;
            int shown = (int)(room.Height / CodexProse.LineHeight);
            (state.PlaceTextScroll.Max + shown).Should().BeGreaterThanOrEqualTo(lines, CodexPlaces.All[i].Id);
            for (int l = 0; l < lines; l++)
            {
                CodexProseLine line = codex.Places.Prose[l];
                (font.MeasureString(line.Text.AsSpan(line.Start, line.Length), default, UiMetrics.BodyScale).Width + line.Indent)
                    .Should().BeLessThanOrEqualTo(room.Width + 1f, $"{CodexPlaces.All[i].Id} keeps its words inside the page");
            }
        }

        foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
        {
            CodexProse prose = new();
            prose.Add(font, GameText.Get(CodexAtlasPage.AboutKey(biome)), new CodexAtlasLayout(CodexModalLayout.Compute(Width, Height)).Description.Width);
            prose.Count.Should().BeLessThanOrEqualTo((int)CodexAtlasLayout.DescriptionLines, $"{biome} is said over its natives");
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void NoNameOfALandInItsCell_IsCut(string code)
    {
        using BitmapFont font = this.Bake(code);
        CodexAtlasLayout layout = new(CodexModalLayout.Compute(Width, Height));

        _sprites.Begin(DepthSortMode.Immediate, transformMatrix: Matrix4x4.Identity);
        List<string> cut = [];
        foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
        {
            RectangleF label = layout.NameRect((int)biome);
            if (TwoLineText.Draw(_sprites, font, GameText.Get(GameText.BiomeKey(biome)), in label, UiPalette.TextPrimary, centered: true))
            {
                cut.Add(GameText.Get(GameText.BiomeKey(biome)));
            }
        }

        _sprites.End();
        cut.Should().BeEmpty();
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void NoNameOfAPlace_IsCut(string code)
    {
        using BitmapFont font = this.Bake(code);
        RectangleF title = new CodexPlacesLayout(CodexModalLayout.Compute(Width, Height)).Title;
        RectangleF name = title with { Height = 52f };

        _sprites.Begin(DepthSortMode.Immediate, transformMatrix: Matrix4x4.Identity);
        string[] cut = [.. CodexPlaces.All.Select(static p => GameText.Get(p.NameKey))
            .Where(text => TwoLineText.Draw(_sprites, font, text, in name, UiPalette.TextWarm, centered: false, UiMetrics.TitleScale))];
        _sprites.End();

        cut.Should().BeEmpty();
    }

    [Fact]
    public void AnOverflowingPage_IsScrolledWithTheWheelAndTheKeyboard()
    {
        using BitmapFont font = this.Bake("vi");
        using GameFontSet fonts = new(font);
        CodexModalWidget codex = this.Codex();
        CodexModalState state = new() { ActiveTab = CodexModalTab.Places };
        const int LowHeight = 330;
        this.Draw(codex, state, fonts, LowHeight);
        state.PlaceTextScroll.IsScrollable.Should().BeTrue();

        CodexModalLayout modal = CodexModalLayout.Compute(Width, LowHeight);
        codex.HandleScroll(1, WindowRecordStage.Middle(modal.RightPane), state, Width, LowHeight);
        state.PlaceTextScroll.First.Should().Be(1);

        FocusTargets targets = new();
        codex.CollectFocus(targets, state, Width, LowHeight);
        int slider = Enumerable.Range(0, targets.Count).Single(targets.IsSlider);
        targets.TakeKey(slider, EditingKey.End);
        state.PlaceTextScroll.First.Should().Be(state.PlaceTextScroll.Max);
        targets.TakeKey(slider, EditingKey.Home);
        state.PlaceTextScroll.First.Should().Be(0);
    }

    [Fact]
    public void UnchangedFrames_WithPicturesAndATip_AllocateNothing()
    {
        using BitmapFont font = this.Bake("vi");
        using GameFontSet fonts = new(font);
        CodexModalWidget codex = this.Codex();
        _ = _map.Chunks.Mark(1, 1, MapLandmarkKind.RiverVillage);
        CodexPlacesLayout layout = new(CodexModalLayout.Compute(Width, Height));
        ScrollRangeProbe(out RectangleF cell, layout);

        CodexModalState places = new() { ActiveTab = CodexModalTab.Places };
        CodexModalState biomes = new() { ActiveTab = CodexModalTab.Biomes };
        Vector2 mouse = WindowRecordStage.Middle(cell);

        AllocationProbe.Measure(50, warmupIterations: 50, _ => this.Draw(codex, places, fonts, Height, mouse)).Bytes.Should().Be(0L);
        AllocationProbe.Measure(50, warmupIterations: 50, _ => this.Draw(codex, biomes, fonts)).Bytes.Should().Be(0L);
    }

    private static void ScrollRangeProbe(out RectangleF cell, CodexPlacesLayout layout)
    {
        CodexModalState state = new();
        layout.Wall(state.PlaceScroll).Fit(CodexPlaces.All.Length);
        _ = layout.Wall(state.PlaceScroll).TryGet(0, CodexPlaces.All.Length, out _, out cell);
    }

    private static CodexPlace Place(string id) => CodexPlaces.All.Single(p => p.Id == id);

    private static Localizer Words(string code)
    {
        Localizer words = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!));
        _ = words.SetLanguage(code);
        return words;
    }

    private BitmapFont Bake(string code)
    {
        GameText.Current = Words(code);
        return PriceLineFitTests.Bake(code);
    }

    private CodexModalWidget Codex() => new(_world, _world, _world.Codex, _world.Achievements, _map.Chunks);

    private void Draw(CodexModalWidget codex, CodexModalState state, GameFontSet fonts, int height = Height, Vector2? mouse = null) =>
        codex.Render(
            new WindowFrame(_art, _sprites, _geometry, _skin, fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, height, mouse, 0f, 1f),
            state,
            pointerDown: false);
}
