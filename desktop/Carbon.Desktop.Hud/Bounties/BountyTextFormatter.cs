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

    public static string FormatObjective(CachedText cache, IWorldReadModel world, in BountyContractView contract)
    {
        string target = ResolveTargetName(world, contract.ObjectiveKind, contract.TargetId);
        return contract.ObjectiveKind switch
        {
            BountyObjectiveKind.KillOverworldMonster => cache.Format("bounty.obj.overworld", new TextArg("target", target), new TextArg("count", contract.RequiredCount)),
            BountyObjectiveKind.KillCavernMonster => cache.Format("bounty.obj.cavern", new TextArg("target", target), new TextArg("count", contract.RequiredCount)),
            BountyObjectiveKind.DeliverMaterial => cache.Format("bounty.obj.deliver", new TextArg("target", target), new TextArg("count", contract.RequiredCount)),
            BountyObjectiveKind.KillBossOrElite => cache.Format("bounty.obj.boss", new TextArg("target", target), new TextArg("count", contract.RequiredCount)),
            BountyObjectiveKind.None or _ => target,
        };
    }
}
