// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Bounties;
using Carbon.Application.World.Entropy;
using Carbon.Creatures;
using Carbon.Items.Catalog;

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
    public SharedBounties(IBountyStore store, GameplayEntropy entropy, CreatureContent creatures, ItemCatalog? items)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(entropy);
        ArgumentNullException.ThrowIfNull(creatures);
        _creatures = creatures;
        this.Service = new BountyService(entropy, entropy.BountyKey, store, this.PolicyFor(items));
    }

    /// <summary>Gets what deals and stores the contracts.</summary>
    public BountyService Service { get; }

    /// <summary>Gets the progress in memory.</summary>
    internal BountyProgressBook Progress { get; } = new();

    /// <summary>Renews what a contract can ask and pay after a reload of the game data.</summary>
    public void ApplyGameData(WorldCatalogSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        this.Service.UpdatePolicy(this.PolicyFor(snapshot.Economy?.Items));
    }

    /// <summary>
    /// Forgets the boards of earlier runs (boot). The day counter starts again with each run (ADR-077), so their rows would
    /// come back when its day numbers come round: none is kept but a board that holds a contract, which waits for its hunter.
    /// </summary>
    public Task ForgetEarlierRunsAsync(CancellationToken ct) => this.Service.Store.DeleteBeforeDayAsync(int.MaxValue, ct);

    private BountyBoardPolicy PolicyFor(ItemCatalog? items) =>
        BountyBoardPolicy.FromCatalogs(_creatures.Catalog, items, _creatures.Spawning);
}
