// Copyright (c) 2026 PPN Systems. All rights reserved.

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
