// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Config;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Loot;

/// <summary>Whether an over-levelled looter keeps an item drop (<c>economy.json</c> <c>itemDropLevelPenalty</c>).</summary>
public static class ItemDropKeep
{
    /// <summary>Draws against a keep percentage; nothing is drawn when the answer is certain.</summary>
    public static bool Draw(int keepPercent, ref DeterministicRandom random) =>
        keepPercent >= 100 || (keepPercent > 0 && random.NextInt(0, 100) < keepPercent);

    /// <summary>
    /// Draws for a drop that has no loot table of its own, such as a worn piece or a map. Without rules every drop is kept.
    /// </summary>
    public static bool Draw(DropLevelPenaltyConfig? rules, int sourceLevel, int playerLevel, bool isBoss, ref DeterministicRandom random) =>
        rules is null || Draw(LootTable.ComputeItemDropKeepPercent(rules, sourceLevel, playerLevel, isBoss), ref random);
}
