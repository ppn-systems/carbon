// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Biomes;

namespace Carbon.Application.World.Codex;

/// <summary>
/// Pure, zero-allocation evaluator for the 12 unlockable Codex titles (ADR-079).
/// </summary>
internal static class CodexTitleEvaluator
{
    /// <summary>Total number of unlockable Codex titles (IDs <c>1..12</c>).</summary>
    public const ushort TitleCount = 12;

    /// <summary>
    /// Evaluates all 12 title milestone predicates against <paramref name="codex"/> and sets newly unlocked bits.
    /// </summary>
    /// <returns>The lowest newly unlocked title ID (<c>1..12</c>), or <c>0</c> if none unlocked.</returns>
    public static ushort Evaluate(PlayerCodexState codex)
    {
        int biomeCount = BitOperations.PopCount(codex.DiscoveredBiomeMask);
        bool hasCavernBiome = (codex.DiscoveredBiomeMask & (1u << (byte)BiomeKind.Cavern)) != 0;

        ulong before = codex.UnlockedTitleMask;
        ulong next = before;

        if (biomeCount >= 4)
        {
            next |= 1UL << 1;
        }

        if (biomeCount >= 10)
        {
            next |= 1UL << 2;
        }

        if (biomeCount >= 16)
        {
            next |= 1UL << 3;
        }

        if (codex.DistinctMonstersKilled >= 10)
        {
            next |= 1UL << 4;
        }

        if (codex.DistinctMonstersKilled >= 25)
        {
            next |= 1UL << 5;
        }

        if (codex.DistinctMonstersKilled >= 40 || codex.TotalMonsterKills >= 500)
        {
            next |= 1UL << 6;
        }

        if (hasCavernBiome && codex.CavernMonsterKills >= 25)
        {
            next |= 1UL << 7;
        }

        if (codex.CavernMonsterKills >= 100)
        {
            next |= 1UL << 8;
        }

        if (codex.BossesKilledMask != 0)
        {
            next |= 1UL << 9;
        }

        if (BitOperations.PopCount(codex.BossesKilledMask) >= 4)
        {
            next |= 1UL << 10;
        }

        if (codex.DiscoveredConsumableCount >= 15)
        {
            next |= 1UL << 11;
        }

        if (codex.DiscoveredItemCount >= 40 && biomeCount >= 12 && codex.DistinctMonstersKilled >= 20)
        {
            next |= 1UL << 12;
        }

        codex.UnlockedTitleMask = next;
        ulong added = next & ~before;
        if (added == 0UL)
        {
            return 0;
        }

        return (ushort)BitOperations.TrailingZeroCount(added);
    }
}
