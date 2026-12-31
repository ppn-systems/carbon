// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Desktop.Rendering.Overlays.Plates;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays.LootAndFishing;

/// <summary>
/// The heaps of loot names among the plates: each asks for one place as one block, and its lines go where it was given.
/// </summary>
internal sealed class LootLabelSeating
{
    private readonly int[] _slots = new int[LootLabelStack.Capacity];

    /// <summary>Asks <paramref name="placement"/> for the place of every heap of <paramref name="stack"/>.</summary>
    /// <param name="stack">The names gathered into heaps.</param>
    /// <param name="drops">The drops by the number they were asked with.</param>
    /// <param name="hero">
    /// Where the hero stands, which orders the heaps, and their box on screen: a heap that lies on them is named below
    /// their feet, not over itself.
    /// </param>
    /// <param name="placement">The placing of the frame.</param>
    /// <param name="memories">The places held so far.</param>
    public void Ask(
        LootLabelStack stack,
        RemoteEntityView[] drops,
        (Vector2 World, RectangleF Box) hero,
        NameplatePlacement placement,
        NameplateMemories memories)
    {
        ReadOnlySpan<LootHeap> heaps = stack.Heaps;
        for (int i = 0; i < heaps.Length; i++)
        {
            ref readonly LootHeap heap = ref heaps[i];
            ref readonly RemoteEntityView key = ref drops[heap.Key];
            RectangleF block = heap.Block;
            // The names of a heap at the hero's feet would stand on the hero, even when the heap itself lies under them.
            float feet = heap.Feet;
            if (block.Overlaps(hero.Box) && feet > hero.Box.Y)
            {
                feet = MathF.Max(feet, hero.Box.Y + hero.Box.Height);
                block = block with { Y = MathF.Ceiling(feet) };
            }

            _slots[i] = placement.Add(
                in block, feet, PlatePriority.Loot, Vector2.DistanceSquared(hero.World, key.Position),
                memories.SeatOf(key.NetworkId), owner: key.NetworkId);
        }
    }

    /// <summary>Takes every heap to the place it was given.</summary>
    public void Settle(
        LootLabelStack stack,
        RemoteEntityView[] drops,
        NameplatePlacement placement,
        NameplateMemories memories,
        float dt,
        bool reduceMotion)
    {
        ReadOnlySpan<LootHeap> heaps = stack.Heaps;
        for (int i = 0; i < heaps.Length; i++)
        {
            ref readonly LootHeap heap = ref heaps[i];
            int slot = _slots[i];
            bool shown = slot >= 0 && placement.IsShown(slot);
            ulong id = drops[heap.Key].NetworkId;
            Vector2 offset = default;
            if (shown)
            {
                RectangleF rect = placement.RectOf(slot);
                offset = memories.Move(
                    id, placement.SeatOf(slot), new Vector2(rect.X - heap.Block.X, rect.Y - heap.Block.Y), dt, reduceMotion);
            }

            _ = memories.Step(id, wanted: true, shown, dt);
            stack.Settle(i, offset, shown);
        }
    }
}
