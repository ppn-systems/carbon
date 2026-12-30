// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.Bounties;
using Carbon.Application.Data.Stores.Progression;
using Carbon.Application.World.Core;
using Carbon.Application.World.Entropy;
using Carbon.Creatures;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Bounties;

/// <summary>The bounty contracts of all worlds of a server: what deals and stores them, and the progress in memory.</summary>
public sealed class SharedBounties
{
    private readonly CreatureContent _creatures;

    /// <summary>Initializes a new <see cref="SharedBounties"/>.</summary>
    /// <param name="store">Where the contracts are kept.</param>
    /// <param name="entropy">What the daily boards are dealt with.</param>
    /// <param name="creatures">The monsters a contract can name, and where they spawn.</param>
    /// <param name="items">The items a contract can pay.</param>
    public SharedBounties(BountyStore store, GameplayEntropy entropy, CreatureContent creatures, ItemCatalog? items)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(entropy);
        ArgumentNullException.ThrowIfNull(creatures);
        _creatures = creatures;
        this.Service = new BountyService(entropy, entropy.BountyKey, this.PolicyFor(items));
        this.Progress = new BountyProgressBook(store, this.Service);
    }

    /// <summary>Gets what deals the contracts.</summary>
    public BountyService Service { get; }

    /// <summary>Gets the progress in memory.</summary>
    internal BountyProgressBook Progress { get; }

    /// <summary>Renews what a contract can ask and pay after a reload of the game data.</summary>
    public void ApplyGameData(WorldCatalogSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        this.Service.UpdatePolicy(this.PolicyFor(snapshot.Economy?.Items));
    }

    private BountyBoardPolicy PolicyFor(ItemCatalog? items) =>
        BountyBoardPolicy.FromCatalogs(_creatures.Catalog, items, _creatures.Spawning);
}
