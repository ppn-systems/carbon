// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Bags;

/// <summary>What one bag of <c>item_bags.json</c> holds, and how it is drawn (ADR-230 D2, D3).</summary>
/// <param name="ItemId">The bag.</param>
/// <param name="Picks">Things drawn from it.</param>
/// <param name="Contents">What each thing is drawn from.</param>
public sealed record ItemBag(uint ItemId, int Picks, IReadOnlyList<ItemBagLine> Contents)
{
    /// <summary>Draws what comes out: each item once, equal draws as one stack.</summary>
    /// <param name="random">A stream of this opening alone, from a secret of the server.</param>
    public ItemBagDrop[] Draw(ref DeterministicRandom random)
    {
        int total = 0;
        foreach (ItemBagLine line in this.Contents)
        {
            total += line.Weight;
        }

        List<ItemBagDrop> drops = new(this.Picks);
        for (int pick = 0; pick < this.Picks; pick++)
        {
            int at = random.NextInt(0, total);
            foreach (ItemBagLine line in this.Contents)
            {
                at -= line.Weight;
                if (at < 0)
                {
                    uint item = line.Items[random.NextInt(0, line.Items.Count)];
                    Add(drops, item, random.NextInt(line.Min, line.Max + 1));
                    break;
                }
            }
        }

        return [.. drops];
    }

    /// <summary>
    /// Writes other things this bag can hold into <paramref name="others"/>: each once, none of <paramref name="drops"/>,
    /// beginning at a place <paramref name="start"/> chooses. The order and the choice say nothing of how likely one is.
    /// </summary>
    /// <returns>How many were written.</returns>
    public int Others(ReadOnlySpan<ItemBagDrop> drops, ulong start, Span<uint> others)
    {
        List<uint> all = [];
        foreach (ItemBagLine line in this.Contents)
        {
            foreach (uint item in line.Items)
            {
                if (!all.Contains(item) && !Holds(drops, item))
                {
                    all.Add(item);
                }
            }
        }

        int written = Math.Min(all.Count, others.Length);
        for (int i = 0; i < written; i++)
        {
            others[i] = all[(int)((start + (ulong)i) % (ulong)all.Count)];
        }

        return written;
    }

    private static bool Holds(ReadOnlySpan<ItemBagDrop> drops, uint item)
    {
        foreach (ItemBagDrop drop in drops)
        {
            if (drop.ItemId == item)
            {
                return true;
            }
        }

        return false;
    }

    private static void Add(List<ItemBagDrop> drops, uint item, int count)
    {
        for (int i = 0; i < drops.Count; i++)
        {
            if (drops[i].ItemId == item)
            {
                drops[i] = drops[i] with { Count = drops[i].Count + count };
                return;
            }
        }

        drops.Add(new ItemBagDrop(item, count));
    }
}
