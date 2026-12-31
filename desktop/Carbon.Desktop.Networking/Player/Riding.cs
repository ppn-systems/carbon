// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Items.Catalog;
using Carbon.Simulation.ECS.Systems;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// The mount (ADR-105 D6) and the boat (ADR-094 D5) the hero goes on, judged like the server judges them, from what the
/// client knows too.
/// </summary>
internal sealed class Riding
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly SyncedItemCatalog _items;
    private readonly InventoryBag _bag;
    private readonly StatusEffectState _statusEffects;
    private readonly FlightBody _body;
    private readonly Func<bool> _isDuelling;

    /// <summary>Initializes the riding.</summary>
    /// <param name="world">The replicated world.</param>
    /// <param name="avatar">The local avatar.</param>
    /// <param name="items">The synced items.</param>
    /// <param name="bag">The bag, for the held item.</param>
    /// <param name="statusEffects">The effects on the player.</param>
    /// <param name="body">Whether the hero is dead or flies.</param>
    /// <param name="isDuelling">Whether a duel forbids riding.</param>
    public Riding(
        ReplicatedWorld world,
        LocalAvatar avatar,
        SyncedItemCatalog items,
        InventoryBag bag,
        StatusEffectState statusEffects,
        FlightBody body,
        Func<bool> isDuelling)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _bag = bag ?? throw new ArgumentNullException(nameof(bag));
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _body = body ?? throw new ArgumentNullException(nameof(body));
        _isDuelling = isDuelling ?? throw new ArgumentNullException(nameof(isDuelling));
    }

    /// <summary>
    /// Gets the multiplier of the mount held where it can be ridden, whether or not a hit has thrown the rider; 0
    /// otherwise. Judged at the predicted position, where the next input's speed is taken. Called under the world lock.
    /// </summary>
    public float MountSpeed()
    {
        if (_body.IsDeadOrFlying ||
            _isDuelling() ||
            _world.ChunkWorld is null || _world.Simulation is null || !_world.Simulation.Entities.IsAlive(_avatar.Entity))
        {
            return 0f;
        }

        float speed = MountRules.SpeedOf(_items.Rules, _bag.Container, _bag.SelectedSlot);
        return speed > 0f &&
            MountRules.AllowsRiding(_world.ChunkWorld, _world.Kind, _world.GeneratorKind, _world.Simulation.Entities.GetTransform(_avatar.Entity).Position)
                ? speed
                : 0f;
    }

    /// <summary>Gets whether the hero sits in the saddle.</summary>
    public bool IsRidingNow()
    {
        lock (_world.Gate)
        {
            return !_statusEffects.IsUnsaddled && this.MountSpeed() > 0f;
        }
    }

    /// <summary>Gets the speed of the held boat; 0 without one, when dead or flying.</summary>
    public float HullSpeed() =>
        _body.IsDeadOrFlying ? 0f : BoatRules.HullSpeedOf(_items.Rules, _bag.Container, _bag.SelectedSlot);

    /// <summary>Gets whether the hero is aboard a boat, under the world lock of its own.</summary>
    public bool IsAboardNow()
    {
        lock (_world.Gate)
        {
            return this.IsAboardLocked();
        }
    }

    /// <summary>Gets whether the hero is aboard, judged at the predicted position, where the next input's speed is taken.</summary>
    public bool IsAboardLocked()
    {
        if (_world.Simulation is null || !_world.Simulation.Entities.IsAlive(_avatar.Entity))
        {
            return false;
        }

        return MovementSystem.IsAfloat(this.HullSpeed(), _world.Simulation.Entities.GetTransform(_avatar.Entity).Position, _world.ChunkWorld?.Physics);
    }
}
