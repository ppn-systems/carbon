// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Testing;

/// <summary>
/// A small <c>enchantments.json</c> of a test's own, so that what a test records about a draw does not move when the
/// shipped weights are tuned. Its scrolls are items of the shipped <c>items.json</c>.
/// </summary>
internal static class TestEnchantments
{
    /// <summary>The document text.</summary>
    public const string Json = """
        {
          "version": 1,
          "limits": { "maxLinesDefault": 3, "maxLinesHighTier": 4, "highTierMinItemTier": 4,
            "offenseBudgetPercent": 15, "defenseBudgetPercent": 15, "utilityBudgetPercent": 25 },
          "ranks": [ { "scroll": "enchant_scroll_minor", "grade": "minor", "maxItemTier": 0, "weights": [40, 30, 15, 10, 0] } ],
          "services": { "cleansingScroll": "cleansing_scroll", "rerollScroll": "reroll_scroll", "rerollWeights": [30, 35, 25, 10, 0] },
          "cost": { "baseGoldByTier": [100, 200, 300, 400, 500, 600], "growthPercent": 200, "maxGrowthMultiplier": 50,
            "serviceGoldPercent": 50 },
          "families": [ { "id": "beast", "monsters": ["frost_wolf"] } ],
          "enchants": [
            { "id": "edge", "numericId": 1, "category": "offense", "appliesTo": ["weapon"], "effect": "weaponDamagePercent",
              "maxRank": 5, "values": [2, 3, 4, 5, 6], "budgetScale": 1, "weight": 70, "minItemTier": 1 },
            { "id": "haste", "numericId": 2, "category": "offense", "appliesTo": ["weapon"], "effect": "attackSpeedPercent",
              "maxRank": 4, "values": [2, 3, 4, 5], "budgetScale": 1, "weight": 45, "minItemTier": 1 },
            { "id": "focus", "numericId": 3, "category": "offense", "appliesTo": ["weapon"], "effect": "critChancePercent",
              "maxRank": 3, "values": [1, 2, 3], "budgetScale": 2, "weight": 25, "minItemTier": 2 },
            { "id": "hunter", "numericId": 4, "category": "offense", "appliesTo": ["weapon"], "effect": "beastBanePercent",
              "maxRank": 2, "values": [4, 8], "budgetScale": 1, "weight": 10, "minItemTier": 1, "family": "beast" },
            { "id": "hide", "numericId": 5, "category": "defense", "appliesTo": ["armor", "accessory"], "effect": "armorPercent",
              "maxRank": 5, "values": [2, 3, 4, 5, 6], "budgetScale": 1, "weight": 60, "minItemTier": 1 },
            { "id": "vigor", "numericId": 6, "category": "defense", "appliesTo": ["armor"], "effect": "healthPerItemLevel",
              "maxRank": 5, "values": [2, 3, 4, 5, 6], "budgetScale": 1, "weight": 35, "minItemTier": 1 },
            { "id": "stride", "numericId": 7, "category": "utility", "appliesTo": ["armor", "accessory"], "effect": "moveSpeedPercent",
              "maxRank": 3, "values": [2, 3, 4], "budgetScale": 2, "weight": 30, "minItemTier": 1 },
            { "id": "care", "numericId": 8, "category": "utility", "appliesTo": ["any"], "effect": "durabilityLossPercent",
              "maxRank": 5, "values": [5, 10, 15, 20, 25], "budgetScale": 1, "weight": 20, "minItemTier": 1 }
          ]
        }
        """;
}
