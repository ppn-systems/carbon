// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Creatures.Definitions;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Abstractions.World.Ports;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Maps.Biomes;

namespace Carbon.App.Hud.Activities.Bounties.Rendering;

/// <summary>
/// Resolves localized monster/item target names and formatted objective strings for bounty UI widgets (ADR-077).
/// </summary>
internal static class BountyTextFormatter
{
    public static string ResolveTargetName(IWorldCombatView combat, ushort targetId)
    {
        if (combat.ResolveMonsterNameKey(targetId) is { } monsterKey)
        {
            return GameText.Get(monsterKey);
        }

        return string.Create(CultureInfo.InvariantCulture, $"#{targetId}");
    }

    // The board calls every hunt under the ground a cavern hunt; where one of the underworld lives is told here.
    private static bool LivesDeep(IWorldCombatView combat, ushort targetId)
    {
        ReadOnlySpan<MonsterDefinition> all = combat.Monsters.Current.Definitions;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].ArchetypeId != targetId)
            {
                continue;
            }

            for (int b = 0; b < all[i].PreferredBiomes.Count; b++)
            {
                if (BiomeLand.IsDeep(all[i].PreferredBiomes[b]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static string GetTierName(BountyTier tier) => tier switch
    {
        BountyTier.Wood => GameText.Get("bounty.tier.wood"),
        BountyTier.Bronze => GameText.Get("bounty.tier.bronze"),
        BountyTier.Iron => GameText.Get("bounty.tier.iron"),
        BountyTier.Silver => GameText.Get("bounty.tier.silver"),
        BountyTier.Gold => GameText.Get("bounty.tier.gold"),
        BountyTier.Platinum => GameText.Get("bounty.tier.platinum"),
        BountyTier.Mythril => GameText.Get("bounty.tier.mythril"),
        BountyTier.Mythic or _ => GameText.Get("bounty.tier.mythic"),
    };

    /// <summary>The words for a refusal; <see cref="BountyRefusal.None"/> has none and is not asked.</summary>
    public static string RefusalText(BountyRefusal refusal) => GameText.Get(refusal switch
    {
        BountyRefusal.TooFar => "bounty.error.too_far",
        BountyRefusal.NoRoom => "bounty.error.no_room",
        BountyRefusal.NotPossible or BountyRefusal.None or _ => "bounty.error.not_possible",
    });

    public static string FormatObjective(CachedText cache, IWorldCombatView combat, in BountyContractView contract)
    {
        string target = ResolveTargetName(combat, contract.TargetId);
        return contract.ObjectiveKind switch
        {
            BountyObjectiveKind.KillOverworldMonster => cache.Format(
                "bounty.obj.overworld",
                new TextArg("target", target),
                new TextArg("cur", contract.CurrentCount),
                new TextArg("req", contract.RequiredCount)),
            BountyObjectiveKind.KillCavernMonster => cache.Format(
                LivesDeep(combat, contract.TargetId) ? "bounty.obj.underworld" : "bounty.obj.cavern",
                new TextArg("target", target),
                new TextArg("cur", contract.CurrentCount),
                new TextArg("req", contract.RequiredCount)),
            // A keeper is not met by chance, so its poster says where it lives.
            BountyObjectiveKind.KillBossOrElite => cache.Format(
                contract.TargetId == RootFireKeeper.ArchetypeId ? "bounty.obj.keeper" : "bounty.obj.boss",
                new TextArg("target", target),
                new TextArg("cur", contract.CurrentCount),
                new TextArg("req", contract.RequiredCount)),
            BountyObjectiveKind.None or _ => target,
        };
    }
}
