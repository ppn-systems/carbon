// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Gameplay.Input;
using Carbon.App.Gameplay.Input.WorldPresses;
using Carbon.App.Gameplay.Interaction;
using Carbon.App.Hud.Composition;
using Carbon.App.Input;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Composition.Passes;
using Carbon.App.Rendering.World.Frame;
using Carbon.App.Rendering.World.Loot;
using Carbon.App.Rendering.World.Structures;
using Carbon.App.Rendering.World.Structures.Lighting;
using Carbon.App.VectorArt;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-228 D11: nothing under the pointer or near the hero tells what a standing cracked wall hides.</summary>
public sealed class HiddenChamberPointerTests
{
    private const float TileSize = 32f;

    [Fact]
    public async Task Outline_OfAStoneInAChamber_IsDrawnOnlyOnceTheWallIsDown()
    {
        ChunkWorld2D world = HiddenChamberPictureTests.World(out HiddenChamberSite chamber);
        (int x, int y) = StoneIn(world, chamber);
        RecordingWorldSession session = new() { World = world, PlayerPosition = new Vector2(x, y) * TileSize };
        await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable held = session.ConfigureAwait(true);
        using GeometryCapture capture = new();
        AimPass pass = new(new LoadedArt(null, new LootDropTracker()));
        WorldFrame frame = new() { Chunks = world };
        IReadOnlyList<VertexColor> Aim() =>
            capture.Draw(batch => pass.Draw(in frame, batch, new PlacementPreview(true, x, y), palette: null, session, session));

        Aim().Should().BeEmpty("the wall stands");
        HiddenChamberPictureTests.BreakWall(world, chamber);

        Aim().Should().NotBeEmpty("the stone is there to aim at");
    }

    [Fact]
    public async Task CreativePick_OfAStoneInAChamber_TakesItsYieldOnlyOnceTheWallIsDown()
    {
        ChunkWorld2D world = HiddenChamberPictureTests.World(out HiddenChamberSite chamber);
        (int x, int y) = StoneIn(world, chamber);
        RecordingWorldSession session = new() { World = world };
        await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable held = session.ConfigureAwait(true);
        IWorldCombatView combat = Substitute.For<IWorldCombatView>();
        combat.IsLocalPlayerCreative.Returns(true);
        IBagRequests bag = Substitute.For<IBagRequests>();
        using HudOverlay hud = new(session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>());
        CreativePickPress press = new(bag, session, combat, session, hud, new PointerOverHud(combat, hud));
        WorldPress click = new(new DesktopInputFrame { MiddleClickPressed = true }, Vector2.Zero, x, y, 1280, 720, HudShown: false);

        _ = press.TryHandle(in click);
        bag.DidNotReceiveWithAnyArgs().TryCreativeSetSlot(default, default, default);
        HiddenChamberPictureTests.BreakWall(world, chamber);
        _ = press.TryHandle(in click);

        bag.ReceivedWithAnyArgs(1).TryCreativeSetSlot(default, default, default);
    }

    [Fact]
    public async Task CacheInAChamber_IsOfferedAndLitOnlyOnceTheWallIsDown()
    {
        ChunkWorld2D world = HiddenChamberPictureTests.World(out HiddenChamberSite chamber, site => site.Cache is not null);
        (int x, int y) = chamber.Cache!.Value;
        world.Buildings.ForcePlaceStructure(x, y, StructureKind.MinerCache);
        Vector2 beside = new((x + 1.5f) * TileSize, (y + 0.5f) * TileSize);
        RecordingWorldSession session = new() { World = world, PlayerPosition = beside };
        await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable held = session.ConfigureAwait(true);
        InteractionCollector collector = new(
            session, Substitute.For<ITravelSession>(), session, session, Substitute.For<INpcCapabilityLookup>(), Substitute.For<IQuestSession>());
        InteractionCandidate[] found = new InteractionCandidate[InteractionCollector.MaxCandidates];

        bool Offered()
        {
            int count = collector.Collect(found, doorsOnly: false);
            return Array.Exists(found[..count], c => c.Target.TileX == x && c.Target.TileY == y);
        }

        Offered().Should().BeFalse("the wall stands");
        Lights(world, x, y).Should().BeEmpty("the wall stands");
        HiddenChamberPictureTests.BreakWall(world, chamber);

        Offered().Should().BeTrue();
        Lights(world, x, y).Should().NotBeEmpty();
    }

    private static List<PointLight> Lights(ChunkWorld2D world, int x, int y)
    {
        StationFires fires = new();
        using GeometryCapture capture = new();
        List<PointLight> lights = [];
        RectangleF view = new((x - 4) * TileSize, (y - 4) * TileSize, 8 * TileSize, 8 * TileSize);
        FireScene scene = new(0f, 1.5f, 0f, true, false, false, CollectLights: true, default);
        _ = capture.Draw(batch => fires.Draw(batch, world, lights, in view, in scene));
        return lights;
    }

    // A stone that stands in the chamber.
    private static (int X, int Y) StoneIn(ChunkWorld2D world, HiddenChamberSite chamber)
    {
        foreach ((int x, int y) in chamber.Floor)
        {
            if (world.Props.TryPeekPropAt(x, y, out MapProp prop) && prop.Destructibility.IsDestructible && !prop.Destructibility.IsDestroyed)
            {
                return (x, y);
            }
        }

        throw new InvalidOperationException("the chamber holds no stone");
    }
}
