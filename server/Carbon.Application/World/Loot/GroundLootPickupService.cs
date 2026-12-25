// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Economy.Loot;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Loot;

/// <summary>
/// Players picking up ground loot: an explicit pickup within a range, and the per-tick auto-collect of nearby stacks.
/// Items go into the bag, gold and diamond piles into the wallet. Called only under the world lock; allocation-free per
/// tick.
/// </summary>
internal sealed class GroundLootPickupService
{
    private readonly WorldSimulation _simulation;
    private readonly GroundLootBook _book;
    private readonly GroundLootWalkover _walkover;
    private readonly IWorldClock _clock;
    private readonly Func<Vector2, Vector2, bool> _hasClearLine;
    private readonly BagPickup _bag;
    private readonly WalletPickup _wallet;
    private readonly List<ulong> _pickupScratch = new(32);

    /// <summary>Initializes a new instance of the <see cref="GroundLootPickupService"/> class.</summary>
    /// <param name="simulation">The world simulation that holds the players.</param>
    /// <param name="book">What lies on the ground.</param>
    /// <param name="walkover">Which stacks a walker collects.</param>
    /// <param name="clock">The world clock.</param>
    /// <param name="hasClearLine">Whether no wall stands between two points.</param>
    /// <param name="bag">Takes item stacks.</param>
    /// <param name="wallet">Takes currency piles.</param>
    public GroundLootPickupService(
        WorldSimulation simulation,
        GroundLootBook book,
        GroundLootWalkover walkover,
        IWorldClock clock,
        Func<Vector2, Vector2, bool> hasClearLine,
        BagPickup bag,
        WalletPickup wallet)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _book = book ?? throw new ArgumentNullException(nameof(book));
        _walkover = walkover ?? throw new ArgumentNullException(nameof(walkover));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _hasClearLine = hasClearLine ?? throw new ArgumentNullException(nameof(hasClearLine));
        _bag = bag ?? throw new ArgumentNullException(nameof(bag));
        _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
    }

    /// <summary>Picks up every ground-loot stack within auto-pickup range of <paramref name="playerPos"/> that fits.</summary>
    public void CollectNearbyGroundLoot(PlayerState state, Vector2 playerPos)
    {
        if (_book.Count == 0)
        {
            return;
        }

        _pickupScratch.Clear();
        _walkover.Collect(playerPos, state.Session.CharacterId, _pickupScratch);
        for (int i = 0; i < _pickupScratch.Count; i++)
        {
            _ = this.TryPickup(state, _pickupScratch[i], GroundDrop.AutoCollectRadius * GroundDrop.AutoCollectRadius);
        }
    }

    /// <summary>
    /// Takes the ground-loot stack <paramref name="lootNetId"/>, or as much of it as fits, when it lies within
    /// <paramref name="maxRangeSq"/>, is the player's to take and no wall hides it (ADR-139). Returns
    /// <see langword="false"/> when nothing was taken.
    /// </summary>
    public bool TryPickup(PlayerState state, ulong lootNetId, float maxRangeSq)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (_bag.IsLocked(state) ||
            !_book.TryLocate(lootNetId, out LocatedDrop located) ||
            !_simulation.Entities.HasTransform(state.Entity))
        {
            return false;
        }

        Vector2 playerPos = _simulation.Entities.GetTransform(state.Entity).Position;
        if (located.DistanceSq(playerPos) > maxRangeSq ||
            !located.Drop.CanBePickedUpBy(state.Session.CharacterId, _clock.CurrentTick) ||
            !_hasClearLine(playerPos, located.Position))
        {
            return false;
        }

        return located.Drop.IsCurrency ? _wallet.TryTake(state, in located) : _bag.TryTake(state, in located);
    }
}
