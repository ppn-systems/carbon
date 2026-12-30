// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Items.Crafting;
using Carbon.Items.Smelting;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Smelting;

/// <summary>
/// The furnaces' share of one world tick (ADR-053 D3): every burning furnace advances with <see cref="FurnaceSmelter"/>,
/// whether or not anyone is near, so a furnace keeps smelting while its owner walks away or logs off. One that runs out of
/// input, fuel or room goes out and leaves the set. Every <see cref="SweepIntervalTicks"/> ticks the furnaces that are gone
/// are spilled and their windows closed. Call on the tick, under the world lock; allocation-free.
/// </summary>
internal sealed class FurnaceRound(
    FurnaceTiles tiles,
    BurningFurnaces burning,
    FurnaceChanges changes,
    FurnaceSpill spill,
    FurnaceWatchers watchers,
    WorldTables tables,
    ushort tickRate)
{
    /// <summary>Ticks between sweeps for furnaces that are gone.</summary>
    public const int SweepIntervalTicks = 30;

    private readonly FurnaceTiles _tiles = tiles ?? throw new ArgumentNullException(nameof(tiles));
    private readonly BurningFurnaces _burning = burning ?? throw new ArgumentNullException(nameof(burning));
    private readonly FurnaceChanges _changes = changes ?? throw new ArgumentNullException(nameof(changes));
    private readonly FurnaceSpill _spill = spill ?? throw new ArgumentNullException(nameof(spill));
    private readonly FurnaceWatchers _watchers = watchers ?? throw new ArgumentNullException(nameof(watchers));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly ushort _tickRate = tickRate;

    /// <summary>Advances the burning furnaces by one tick.</summary>
    /// <param name="tick">The current world tick.</param>
    public void TickLocked(ulong tick)
    {
        if (_burning.Count > 0)
        {
            this.AdvanceBurning();
        }

        if (tick % SweepIntervalTicks == 0)
        {
            _spill.SweepLocked();
            _watchers.DismissGone();
        }
    }

    /// <summary>
    /// Lets the burning furnaces work through <paramref name="ticks"/> that were not run (ADR-200 D9). One that goes out
    /// on the way is found out by the next tick.
    /// </summary>
    public void PassLocked(long ticks)
    {
        SmeltingTable table = _tables.ItemRules.RecipeCatalog.Smelting;
        for (int i = 0; i < _burning.Count; i++)
        {
            (int tileX, int tileY) = TileKey.Unpack(_burning[i]);
            if (_tiles.TryGet(tileX, tileY, out ChunkDelta? delta, out FurnaceState furnace))
            {
                FurnaceSmelter.Pass(ref furnace, table, _tickRate, ticks);
                delta.Contents.SetFurnace(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), in furnace);
                _changes.Publish(tileX, tileY, in furnace);
            }
        }
    }

    // Walked backwards: a furnace that goes out is swapped for the last one.
    private void AdvanceBurning()
    {
        SmeltingTable table = _tables.ItemRules.RecipeCatalog.Smelting;
        for (int i = _burning.Count - 1; i >= 0; i--)
        {
            (int tileX, int tileY) = TileKey.Unpack(_burning[i]);
            if (!_tiles.TryGet(tileX, tileY, out ChunkDelta? delta, out FurnaceState furnace))
            {
                _burning.RemoveAt(i);
                continue;
            }

            bool wasSmelting = furnace.IsSmelting;
            FurnaceStep step = FurnaceSmelter.Advance(ref furnace, table, _tickRate);
            delta.Contents.SetFurnace(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), in furnace);
            switch (step)
            {
                case FurnaceStep.Smelting when wasSmelting:
                    break;
                case FurnaceStep.Smelting:
                case FurnaceStep.Produced:
                    _burning.SetLit(tileX, tileY, lit: true);
                    _changes.Publish(tileX, tileY, in furnace);
                    break;
                case FurnaceStep.Idle:
                case FurnaceStep.NoFuel:
                case FurnaceStep.OutputBlocked:
                default:
                    _burning.RemoveAt(i);
                    _burning.SetLit(tileX, tileY, lit: false);
                    _changes.Publish(tileX, tileY, in furnace);
                    break;
            }
        }
    }
}
