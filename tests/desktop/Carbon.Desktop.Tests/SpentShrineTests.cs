// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Travel;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Passes;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;
using RectangleF = Carbon.Graphics.Batching.Common.RectangleF;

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
        ShrineView spent = new([Tx], [Ty]);

        LightsOfTheProps(spent).Should().BeEmpty();
        LightsOfTheSky(spent).Should().BeEmpty();
    }

    // The land round it has lights of its own.
    private static List<PointLight> AtTheShrine(List<PointLight> lights) => [.. lights.Where(light => Vector2.Distance(light.Position, s_centre) < 48f)];

    private static ChunkWorld2D WorldWithAShrine()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 2);
        world.Chunks.TryGet(0, 0, out Chunk2D? chunk).Should().BeTrue();
        chunk!.Props.Add(MapProp.Create(MapPropKind.AncientShrine, Tx, Ty, s_centre.X, s_centre.Y, 24f, isSolid: false, 0x818CF8FFu, 0x4338CAFFu, 1f));
        return world;
    }

    private static List<PointLight> LightsOfTheProps(ShrineView spent)
    {
        RecordingWorldSession session = new() { World = WorldWithAShrine(), Shrines = spent };
        PropImpactPresenter impacts = new(new CombatFeedbackTracker(), new ImpactPresenter(), s_art, new LootDropTracker());
        PropsInView props = new(new(s_art, new LootDropTracker()), impacts);
        WorldFrame frame = new()
        {
            World = session,
            Chunks = session.ChunkWorld,
            View = new ViewBounds(-1000f, -1000f, 1000f, 1000f),
            Feel = ImpactFeelOptions.Default,
        };
        List<PointLight> lights = [];
        props.Collect(in frame, default, 1.5f);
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
