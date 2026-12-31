// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Gameplay.Audio;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Rendering.Composition.Passes;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A frame reads the ground around the hero and never makes it: what a chunk holds comes from the server.</summary>
public sealed class FrameMakesNoGroundTests
{
    [Fact]
    public async Task AFrame_AtTheEdgeOfTheLoadedGround_LoadsNoChunk()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _ = world.Chunks.GetOrCreate(0, 0);
        float tile = world.TileSize;
        // The last tile of the loaded chunk: what is beside it is not loaded.
        Vector2 hero = new((Chunk2D.Size - 0.5f) * tile, 8.5f * tile);
        SubstituteWorldSession session = new();
        await using ConfiguredAsyncDisposable lifetime = session.ConfigureAwait(true);
        SyncedItemCatalog items = new();
        items.Rules.ItemCatalog.TryGetByCode("sapling", out ItemCatalogEntry? sapling).Should().BeTrue();
        session.Inventory[0] = new ItemSlot(sapling!.Id, 1);
        session.Inner.Items.Returns(items);
        session.Inner.ChunkWorld.Returns(world);
        session.Inner.BuildReachTiles.Returns(4f);
        session.Inner.LocalPlayerInterpolatedPosition.Returns(hero);
        int loaded = world.Chunks.ActiveCount;

        // Aim: at the tile beyond the edge.
        using (GeometryCapture capture = new())
        {
            AimPass aim = new(new LoadedArt(null, new LootDropTracker()));
            WorldFrame frame = new() { Chunks = world };
            _ = capture.Draw(batch => aim.Draw(in frame, batch, new PlacementPreview(true, Chunk2D.Size, 8), palette: null, session, session));
        }

        world.Chunks.ActiveCount.Should().Be(loaded, "the aim");

        // Steps: a hero who has just stepped over the edge.
        session.Inner.LocalPlayerInterpolatedPosition.Returns(hero + new Vector2(tile, 0f));
        _ = new WorldSoundProbe().Read(session, new HudUiState(), Vector2.Zero, night: false, rain: 0f);
        world.Chunks.ActiveCount.Should().Be(loaded, "the sounds of steps");

        // Others beyond the edge: one on foot, one with a horse in hand, one with a boat.
        Vector2 beyond = hero + new Vector2(2f * tile, 0f);
        session.Inner.RemoteEntities.Returns([Passer(2, beyond, 0), Passer(3, beyond, 440), Passer(4, beyond, 403)]);
        new WorldSoundProbe().Read(session, new HudUiState(), hero, night: false, rain: 0f).Passers.Length.Should().Be(3);
        world.Chunks.ActiveCount.Should().Be(loaded, "the sounds of others");
        session.Inner.RemoteEntities.Returns([]);

        new WorldSceneTelemetry().Update(
            Substitute.For<IGameWindow>(), session, Substitute.For<ICharacterProfile>(), art: null, Chunk2D.Size, 8);
        world.Chunks.ActiveCount.Should().Be(loaded, "the telemetry of the hero's tile");

        // An act whose contact is beyond the edge.
        ActionState strike = new(ActionAnimationKind.Hammer, 1f, 0.01f, Vector2.UnitX, 0U, 0);
        new ActContactEffects(VectorArtLibrary.LoadOrDefault()).Observe(1UL, in strike, session, hero, Vector2.UnitX, flying: true);
        world.Chunks.ActiveCount.Should().Be(loaded, "an act");

        // The key hints.
        session.Inner.IsReady.Returns(true);
        session.Inner.LocalPlayerInterpolatedPosition.Returns(hero);
        _ = new InteractionController(session).Refresh();
        world.Chunks.ActiveCount.Should().Be(loaded, "the key hints");
    }

    private static RemoteEntityView Passer(ulong id, Vector2 at, ushort held) =>
        new(id, EntityKind.Player, "other", at, Vector2.Zero, 8f, 100f, 100f, EquippedWeaponId: held);
}
