// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Immutable;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Creatures.Bounties;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning.Config;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;

namespace Carbon.Application.Bounties;

/// <summary>What daily bounty contracts are generated from (ADR-077): the target pools and the ticket a mystery pays.</summary>
public sealed class BountyBoardPolicy
{
    private const ushort DefaultLuckyTicketItemId = 369;

    private readonly BountyPools _pools;

    /// <summary>Initializes a new instance of the <see cref="BountyBoardPolicy"/> class.</summary>
    public BountyBoardPolicy(BountyPools pools, ushort luckyTicketItemId)
    {
        _pools = pools ?? throw new ArgumentNullException(nameof(pools));
        this.LuckyTicketItemId = luckyTicketItemId != 0 ? luckyTicketItemId : DefaultLuckyTicketItemId;
    }

    /// <summary>Default fallback policy used when catalogs are omitted in unit tests.</summary>
    public static BountyBoardPolicy Default { get; } = new(BountyPools.Default, DefaultLuckyTicketItemId);

    /// <summary>Gets the Lucky Spin Ticket item ID rolled by mystery bounty payouts.</summary>
    public ushort LuckyTicketItemId { get; }

    /// <summary>Returns the monster archetype target pool for <paramref name="tier"/>.</summary>
    public ImmutableArray<ushort> GetTargetsForTier(BountyTier tier) => _pools.For(tier);

    /// <summary>
    /// The objective of a contract of a slot whose kind is <paramref name="slotKind"/> that names <paramref name="targetId"/>:
    /// a hunt is called a cavern hunt exactly when its species lives there.
    /// </summary>
    public BountyObjectiveKind ObjectiveFor(BountyObjectiveKind slotKind, ushort targetId) =>
        slotKind is BountyObjectiveKind.KillOverworldMonster or BountyObjectiveKind.KillCavernMonster
            ? _pools.Cavern.Contains(targetId) ? BountyObjectiveKind.KillCavernMonster : BountyObjectiveKind.KillOverworldMonster
            : slotKind;

    /// <summary>Builds the policy of the live monster and item definitions.</summary>
    public static BountyBoardPolicy FromCatalogs(MonsterCatalog monsters, ItemCatalog? items, SpawningConfig? spawning = null)
    {
        ushort luckyTicketId = DefaultLuckyTicketItemId;
        if (items is not null)
        {
            ReadOnlySpan<ItemCatalogEntry> allItems = items.All;
            for (int i = 0; i < allItems.Length; i++)
            {
                ItemCatalogEntry entry = allItems[i];
                if (entry.Id is > 0U and <= ushort.MaxValue && string.Equals(entry.Code, "lucky_spin_ticket", StringComparison.Ordinal))
                {
                    luckyTicketId = (ushort)entry.Id;
                }
            }
        }

        return new BountyBoardPolicy(BountyPools.From(monsters, spawning), luckyTicketId);
    }
}
