// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// Resolves localized monster/item target names and formatted objective strings for bounty UI widgets (ADR-077).
/// </summary>
internal static class BountyTextFormatter
{
    public static string ResolveTargetName(IWorldReadModel world, BountyObjectiveKind kind, ushort targetId)
    {
        if (kind == BountyObjectiveKind.DeliverMaterial)
        {
            if (world.Items.Rules.ItemCatalog.TryGet(targetId, out ItemCatalogEntry? item))
            {
                return GameText.ItemName(item.Code, item.Name);
            }

            return string.Create(CultureInfo.InvariantCulture, $"#{targetId}");
        }

        if (world.ResolveMonsterNameKey(targetId) is { } monsterKey)
        {
            return GameText.Get(monsterKey);
        }

        return string.Create(CultureInfo.InvariantCulture, $"#{targetId}");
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

    public static string FormatObjective(CachedText cache, IWorldReadModel world, in BountyContractView contract)
    {
        string target = ResolveTargetName(world, contract.ObjectiveKind, contract.TargetId);
        return contract.ObjectiveKind switch
        {
            BountyObjectiveKind.KillOverworldMonster => cache.Format(
                "bounty.obj.overworld",
                new TextArg("target", target),
                new TextArg("cur", contract.CurrentCount),
                new TextArg("req", contract.RequiredCount)),
            BountyObjectiveKind.KillCavernMonster => cache.Format(
                "bounty.obj.cavern",
                new TextArg("target", target),
                new TextArg("cur", contract.CurrentCount),
                new TextArg("req", contract.RequiredCount)),
            BountyObjectiveKind.DeliverMaterial => cache.Format(
                "bounty.obj.deliver",
                new TextArg("target", target),
                new TextArg("cur", contract.CurrentCount),
                new TextArg("req", contract.RequiredCount)),
            BountyObjectiveKind.KillBossOrElite => cache.Format(
                "bounty.obj.boss",
                new TextArg("target", target),
                new TextArg("cur", contract.CurrentCount),
                new TextArg("req", contract.RequiredCount)),
            BountyObjectiveKind.None or _ => target,
        };
    }
}
