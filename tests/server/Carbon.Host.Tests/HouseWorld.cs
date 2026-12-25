// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests;

/// <summary>An overworld with a patch of clear ground on which players own what a test puts there (ADR-136).</summary>
internal sealed class HouseWorld
{
    private const float TileSize = 32f;
    private const int PatchSize = 9;

    private ulong _nextConnection = 7400UL;

    private HouseWorld(AuthoritativeWorld world, RecordingOutboundSink sink, int left, int top)
    {
        this.World = world;
        this.Sink = sink;
        this.Left = left;
        this.Top = top;
    }

    public AuthoritativeWorld World { get; }

    public RecordingOutboundSink Sink { get; }

    /// <summary>Gets the first column of the clear patch.</summary>
    public int Left { get; }

    /// <summary>Gets the first row of the clear patch.</summary>
    public int Top { get; }

    public static async Task<HouseWorld> CreateAsync()
    {
        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = TestWorld.Create(sink);
        await world.InitializeFromStoreAsync().ConfigureAwait(false);
        (int left, int top) = FindClearPatch(world);
        return new HouseWorld(world, sink, left, top);
    }

    /// <summary>Enters a character on a tile of the patch with <paramref name="held"/> in the selected slot.</summary>
    public (ulong Connection, Guid Character) Enter(int dx, int dy, string? held = null, bool creative = false)
    {
        ulong connection = ++_nextConnection;
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        if (held is not null)
        {
            this.World.ItemRules.ItemCatalog.TryGetByCode(held, out ItemCatalogEntry? item).Should().BeTrue($"'{held}' is an item");
            bag.SetSlot(0, new ItemSlot(item!.Id, 1));
        }

        Vector2 at = this.Centre(dx, dy);
        CharacterTraits traits = CharacterTraits.StarterLoadoutGranted | (creative ? CharacterTraits.CreativeMode : default);
        CharacterRecord hero = new(
            Guid.NewGuid(), Guid.NewGuid(), $"Keeper{connection}", 1, default, at.X, at.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch, Flags: traits);
        this.World.TryEnterWorld(connection, hero).Status.Should().Be(OpStatus.Ok);
        this.World.StepFixedTick();
        return (connection, hero.Id);
    }

    public void Trust(Guid owner, Guid guest) =>
        this.World.LoadBuildPermissions([(StructureOwners.OwnerIdOf(owner), StructureOwners.OwnerIdOf(guest))]);

    public BuildOutcomeCode TryPlace(Guid owner, int dx, int dy, StructureKind type) =>
        this.World.PlaceOwnedStructure(owner, this.Left + dx, this.Top + dy, type, StructureRotation.North);

    public (int X, int Y) Tile(int dx, int dy) => (this.Left + dx, this.Top + dy);

    public Vector2 Centre(int dx, int dy) => new((this.Left + dx + 0.5f) * TileSize, (this.Top + dy + 0.5f) * TileSize);

    public void Place(Guid owner, int dx, int dy, StructureKind type) =>
        this.TryPlace(owner, dx, dy, type).Should().Be(BuildOutcomeCode.Ok, $"{type} fits at ({dx},{dy})");

    /// <summary>Swings once at a tile of the patch and lets the swing and its cooldown pass.</summary>
    public void Swing(ulong connection, int dx, int dy)
    {
        this.World.EnqueueAttackInput(connection, 0UL, this.Centre(dx, dy), 0).Should().Be(OpStatus.Ok);
        for (int tick = 0; tick < TestWorld.TickRate * 2; tick++)
        {
            this.World.StepFixedTick();
        }
    }

    public StructureTile? At(int dx, int dy) =>
        this.World.Chunks.Buildings.TryGetStructure(this.Left + dx, this.Top + dy, out StructureTile tile) ? tile : null;

    public StructureRecord RecordAt(int dx, int dy)
    {
        this.World.Chunks.Construction.TryGetRecord(this.Left + dx, this.Top + dy, out StructureRecord record).Should().BeTrue();
        return record;
    }

    public bool IsWhole(int dx, int dy) => this.At(dx, dy) is { } tile && tile.CurrentDurability >= tile.MaxDurability;

    private static (int X, int Y) FindClearPatch(AuthoritativeWorld world)
    {
        int sx = (int)MathF.Floor(world.DefaultSpawnWorldPosition.X / TileSize);
        int sy = (int)MathF.Floor(world.DefaultSpawnWorldPosition.Y / TileSize);
        for (int radius = 0; radius < 80; radius++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (IsClear(world, sx + dx, sy + dy))
                    {
                        return (sx + dx, sy + dy);
                    }
                }
            }
        }

        throw new InvalidOperationException("The test seed has no clear patch near spawn.");
    }

    private static bool IsClear(AuthoritativeWorld world, int left, int top)
    {
        MapTile first = world.Chunks.Generator.SampleTile(left, top);
        return Enumerable.Range(0, PatchSize * PatchSize).All(i =>
        {
            int x = left + (i % PatchSize);
            int y = top + (i / PatchSize);
            MapTile tile = world.Chunks.PeekTileAtWorld(x, y);
            return !tile.IsSolid && tile.HeightLevel == first.HeightLevel &&
                tile.Biome is not (Carbon.Maps.Biomes.BiomeKind.ShallowWater or Carbon.Maps.Biomes.BiomeKind.DeepOcean or Carbon.Maps.Biomes.BiomeKind.MistySwamp) &&
                !world.Chunks.TryGetPropAt(x, y, out _) && !world.Chunks.Buildings.TryGetStructure(x, y, out _);
        });
    }
}
