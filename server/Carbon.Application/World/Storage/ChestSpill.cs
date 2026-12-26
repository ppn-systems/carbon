// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Loot;
using Carbon.Items.Containers;
using Carbon.Items.Storage;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Data;

namespace Carbon.Application.World.Storage;

/// <summary>
/// What becomes of a chest that is gone: its contents are spilled on the ground where it stood and its windows close. Call
/// under the world lock.
/// </summary>
internal sealed class ChestSpill(
    ChestContents contents,
    ChestWindows windows,
    ChestHalvesReader halves,
    GroundLootService groundLoot,
    float tileSize)
{
    private readonly ChestContents _contents = contents ?? throw new ArgumentNullException(nameof(contents));
    private readonly ChestWindows _windows = windows ?? throw new ArgumentNullException(nameof(windows));
    private readonly ChestHalvesReader _halves = halves ?? throw new ArgumentNullException(nameof(halves));
    private readonly GroundLootService _groundLoot = groundLoot ?? throw new ArgumentNullException(nameof(groundLoot));
    private readonly List<long> _gone = new(16);

    /// <summary>Spills the stocked chests that no longer stand; one removed without a word is caught here.</summary>
    public void SweepLocked()
    {
        if (_contents.StockedCount == 0)
        {
            return;
        }

        _gone.Clear();
        HashSet<long>.Enumerator stocked = _contents.Stocked();
        while (stocked.MoveNext())
        {
            (int tileX, int tileY) = TileKey.Unpack(stocked.Current);
            if (!_halves.TryGetChest(tileX, tileY, out _))
            {
                _gone.Add(stocked.Current);
            }
        }

        for (int i = 0; i < _gone.Count; i++)
        {
            (int tileX, int tileY) = TileKey.Unpack(_gone[i]);
            this.Spill(tileX, tileY);
        }
    }

    /// <summary>
    /// Spills a chest the moment it is torn down, closes its windows and refreshes those of the neighbours whose
    /// double-chest pairing may have changed. Told of every removed structure tile.
    /// </summary>
    public void OnStructureRemovedLocked(int tileX, int tileY)
    {
        this.Spill(tileX, tileY);
        _windows.RefreshAdjacent(tileX, tileY);
    }

    private void Spill(int tileX, int tileY)
    {
        if (_contents.TryRemove(tileX, tileY, out ChestState? chest))
        {
            Vector2 center = new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
            ReadOnlySpan<StoredItemSlot> slots = chest!.Slots;
            for (int s = 0; s < slots.Length; s++)
            {
                if (slots[s].IsEmpty)
                {
                    continue;
                }

                ItemSlot drop = ChestSlotRules.ToItemSlot(in slots[s]);
                float angle = s / (float)slots.Length * MathF.Tau;
                Vector2 offset = new(MathF.Cos(angle) * 6f, MathF.Sin(angle) * 6f);
                _groundLoot.Spawn(center + offset, in drop);
            }
        }

        _windows.Dismiss(tileX, tileY);
    }
}
