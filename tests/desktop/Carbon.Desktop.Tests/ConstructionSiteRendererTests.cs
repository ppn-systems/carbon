// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The progress bar and the label of a building site.</summary>
public sealed class ConstructionSiteRendererTests : IDisposable
{
    private const float Tile = 32f;
    private readonly GeometryCapture _geometry = new();
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;

    public ConstructionSiteRendererTests() => _sprites = new SpriteBatch(_device);

    public void Dispose()
    {
        _sprites.Dispose();
        _device.Dispose();
        _geometry.Dispose();
    }

    [Fact]
    public void DrawMarkers_FrameAtAQuarter_FillsAQuarterOfTheBarAboveTheSite()
    {
        ConstructionSiteRenderer sites = Sites(Site(ConstructionStage.Frame, 0.25f));

        CameraRig2D camera = new(new Camera2D(1280f, 720f), macroView: false);
        _ = _geometry.Draw(batch => sites.DrawMarkers(batch, null, Tile, new ViewBounds(0f, 0f, 640f, 640f), animTime: 0f));
        IReadOnlyList<VertexColor> drawn = _geometry.Draw(batch => sites.DrawBars(batch, camera, OverlayScale.One, Tile));

        // Two tiles from (4, 5): the bar is on the screen, 56 wide, 18 over the middle of the site's far edge.
        Vector2 top = new(5f * Tile, 5f * Tile);
        Vector2 screen = camera.Camera.WorldToScreen(in top);
        float left = MathF.Floor(screen.X - 28f);
        float above = MathF.Floor(screen.Y - 18f);
        Bounds(drawn, UiPalette.BarTrack).Should().Be((left, above, left + 56f, above + 5f));
        Bounds(drawn, UiPalette.Ember).Should().Be((left, above, left + 14f, above + 5f));
    }

    [Fact]
    public void DrawMarkers_SiteUnderARoofThatShows_IsLeftOut()
    {
        BuildingGrid grid = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)).Buildings;
        for (int x = 2; x <= 8; x++)
        {
            for (int y = 3; y <= 9; y++)
            {
                if (x is 2 or 8 || y is 3 or 9)
                {
                    grid.ForcePlaceStructure(x, y, StructureKind.WoodWall);
                }
            }
        }

        Houses houses = new(Tile, new ProceduralWorldGenerator(1337UL));
        houses.Survey.Refresh(grid, new ViewBounds(0f, 0f, 640f, 640f));
        houses.Opacity.Follow(new RectangleF(600f, 600f, 22f, 36f), 0f, reduceMotion: true);
        ConstructionSiteRenderer sites = Sites(Site(ConstructionStage.Frame, 0.25f));

        IReadOnlyList<VertexColor> drawn = _geometry.Draw(batch =>
            sites.DrawMarkers(batch, null, Tile, new ViewBounds(0f, 0f, 640f, 640f), animTime: 0f, houses.Cover));

        drawn.Should().BeEmpty();
    }

    [Theory]
    [InlineData(ConstructionStage.Frame, false, "build.progress")]
    [InlineData(ConstructionStage.Blueprint, false, "build.needs_materials")]
    [InlineData(ConstructionStage.Complete, true, "build.deconstructing")]
    public void DrawText_SiteNearThePlayer_LabelsItAboveTheSite(ConstructionStage stage, bool deconstruction, string key)
    {
        ConstructionSiteRenderer sites = Sites(Site(stage, 0.4f) with { IsDeconstruction = deconstruction });
        using BitmapFont font = Font();
        CameraRig2D camera = new(new Camera2D(1280f, 720f), macroView: false);
        Vector2 above = new(160f, 160f);
        string text = GameText.Format(key, new TextArg("percent", 40));
        Vector2 screen = camera.Camera.WorldToScreen(in above);
        TextMeasureOutcome size = font.MeasureString(text, TextLayoutOptions.Default, 1f);
        ColorRgba color = deconstruction ? new ColorRgba(253, 186, 116, 255) : new ColorRgba(191, 219, 254, 255);
        object[] expected = this.Queued(() => _sprites.DrawOutlinedString(
            font,
            text,
            new Vector2(MathF.Round(screen.X - (size.Width * 0.5f)), MathF.Round(screen.Y - 22f - MathF.Ceiling(size.Height))),
            color,
            new ColorRgba(10, 12, 18, 255),
            1f));

        object[] drawn = this.Queued(() => sites.DrawText(_sprites, font, OverlayScale.One, camera, above, Tile));

        expected.Should().NotBeEmpty();
        drawn.Should().Equal(expected);
    }

    [Fact]
    public void DrawText_SiteOutOfReachOfTheLabels_DrawsNothing()
    {
        ConstructionSiteRenderer sites = Sites(Site(ConstructionStage.Frame, 0.4f));
        using BitmapFont font = Font();

        object[] drawn = this.Queued(() => sites.DrawText(_sprites, font, OverlayScale.One, new CameraRig2D(new Camera2D(1280f, 720f), macroView: false), new Vector2(160f + 261f, 160f), Tile));

        drawn.Should().BeEmpty();
    }

    private static ConstructionMarker Site(ConstructionStage stage, float progress) =>
        new(4, 5, 2, 1, StructureKind.Workbench, StructureRotation.North, stage, progress, IsDeconstruction: false);

    private static ConstructionSiteRenderer Sites(ConstructionMarker marker)
    {
        IWorldConstructionView world = Substitute.For<IWorldConstructionView>();
        world.When(w => w.CopyConstructionMarkers(Arg.Any<List<ConstructionMarker>>()))
            .Do(call => call.Arg<List<ConstructionMarker>>().Add(marker));
        ConstructionSiteRenderer sites = new();
        sites.BeginFrame(world);
        return sites;
    }

    private static (float Left, float Top, float Right, float Bottom) Bounds(IReadOnlyList<VertexColor> drawn, ColorRgba color)
    {
        VertexColor[] quad = [.. drawn.Where(v => v.Color == color.PackedValue)];
        quad.Should().HaveCount(4);
        return (quad.Min(v => v.Position.X), quad.Min(v => v.Position.Y), quad.Max(v => v.Position.X), quad.Max(v => v.Position.Y));
    }

    private static BitmapFont Font()
    {
        LocaleInfo locale = GameText.Current.Locales.Single(info => info.Code == "en");
        return TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(locale));
    }

    private object[] Queued(Action draw)
    {
        _sprites.Begin();
        draw();
        object[] queued = BatchContents.QueuedSprites(_sprites);
        _sprites.End();
        return queued;
    }
}
