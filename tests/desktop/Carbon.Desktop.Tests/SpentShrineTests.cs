// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Shrines;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Composition.Passes;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Desktop.Rendering.World.Sky.Motes;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A shrine prayed at today sleeps: no light of its art, no spark over it (prompt 347, D3).</summary>
public sealed class SpentShrineTests
{
    private const float Tile = 32f;
    private const int Tx = 3;
    private const int Ty = 4;

    private static readonly Vector2 s_centre = new((Tx * Tile) + 16f, (Ty * Tile) + 16f);
    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadOrDefault()!;

    [Fact]
    public void A_spent_shrine_gives_no_light()
    {
        LightsOfTheProps(default).Should().ContainSingle("an awake shrine glows");
        LightsOfTheSky(default).Should().ContainSingle();
        ShrineView spent = new([new ShrineTileWire { TileX = Tx, TileY = Ty }]);

        LightsOfTheProps(spent).Should().BeEmpty();
        LightsOfTheSky(spent).Should().BeEmpty();
    }

    // The land round it has lights of its own.
    private static List<PointLight> AtTheShrine(List<PointLight> lights) => [.. lights.Where(light => Vector2.Distance(light.Position, s_centre) < 48f)];

    [Fact]
    public void A_spent_shrine_is_drawn_dimmed()
    {
        uint[] awake = Drawn(default);
        uint[] asleep = Drawn(new ShrineView([new ShrineTileWire { TileX = Tx, TileY = Ty }]));

        asleep.Should().Equal(awake.Select(Dimmed), "every shape of its own is at 0.6 of its brightness");
        ColorRgba rune = new(0x38, 0xBD, 0xF8, 255);
        awake.Should().Contain(rune.PackedValue);
        asleep.Should().Contain(Dimmed(rune.PackedValue)).And.NotContain(rune.PackedValue);
    }

    private static uint Dimmed(uint packed)
    {
        uint dimmed = packed & 0xFF000000u;
        for (int shift = 0; shift < 24; shift += 8)
        {
            dimmed |= (uint)(byte)(((packed >> shift) & 0xFFu) * 0.6f) << shift;
        }

        return dimmed;
    }

    // The colours of the shrine as the standing pass draws it.
    private static uint[] Drawn(ShrineView spent)
    {
        RecordingWorldSession session = Session(spent);
        LoadedArt art = new(s_art, new LootDropTracker());
        PropImpactPresenter impacts = new(new CombatFeedbackTracker(), new ImpactPresenter(), s_art, new LootDropTracker());
        PropsInView props = new(art, impacts);
        WorldFrame frame = Frame(session);
        props.Collect(in frame, default, 1.5f, session.Travel);
        int shrine = 0;
        while (props.Standing[shrine].Prop.WorldPosition != s_centre)
        {
            shrine++;
        }

        using HeadlessGeometry geometry = new(1.5f);
        new PropsPainter(art, props, impacts, new GrassBend(), new HeroSight(), new WeatherMarks()).DrawStanding(in frame, geometry.Batch, shrine);
        return [.. geometry.Vertices.ToArray().Select(v => v.Color)];
    }

    private static RecordingWorldSession Session(ShrineView spent) => new() { World = WorldWithAShrine(), Shrines = spent };

    private static WorldFrame Frame(RecordingWorldSession session) => new()
    {
        Chunks = session.ChunkWorld,
        View = new ViewBounds(-1000f, -1000f, 1000f, 1000f),
        Feel = ImpactFeelOptions.Default,
    };

    private static ChunkWorld2D WorldWithAShrine()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 2);
        world.Chunks.TryGet(0, 0, out Chunk2D? chunk).Should().BeTrue();
        chunk!.Props.Add(MapProp.Create(
            MapPropKind.AncientShrine,
            new PropSite((Tx, Ty), s_centre),
            24f,
            isSolid: false,
            new PropColors(Primary: 0x818CF8FFu, Secondary: 0x4338CAFFu),
            1f));
        return world;
    }

    private static List<PointLight> LightsOfTheProps(ShrineView spent)
    {
        RecordingWorldSession session = Session(spent);
        PropImpactPresenter impacts = new(new CombatFeedbackTracker(), new ImpactPresenter(), s_art, new LootDropTracker());
        PropsInView props = new(new LoadedArt(s_art, new LootDropTracker()), impacts);
        WorldFrame frame = Frame(session);
        List<PointLight> lights = [];
        props.Collect(in frame, default, 1.5f, session.Travel);
        props.HandLightsTo(lights);
        return AtTheShrine(lights);
    }

    private static List<PointLight> LightsOfTheSky(ShrineView spent)
    {
        SkyView night = new(new RectangleF(-500f, -500f, 1000f, 1000f), Vector2.Zero, 3f, 23f, 1f, 0f, Tile, 1.5f, Low: false, ReduceMotion: false);
        List<PointLight> lights = [];
        CrystalMotePainter.Paint(new RecordedCells(), WorldWithAShrine(), lights, in night, in spent);
        return AtTheShrine(lights);
    }
}
