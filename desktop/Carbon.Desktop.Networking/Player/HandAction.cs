// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// The primary action: what the held item does where the player points. It refuses what the server would, predicts the
/// pose, and the server decides the rest.
/// </summary>
internal sealed class HandAction
{
    private readonly PacketOutbox _outbox;
    private readonly LocomotionSession _locomotion;
    private readonly HeldItemRules _held;
    private readonly FishingSession _fishing;
    private readonly ReplicatedWorld _world;
    private readonly OwnActs _acts;
    private readonly AimedAttack _attack;

    /// <summary>Initializes the action.</summary>
    public HandAction(
        PacketOutbox outbox,
        LocomotionSession locomotion,
        HeldItemRules held,
        FishingSession fishing,
        ReplicatedWorld world,
        OwnActs acts,
        AimedAttack attack)
    {
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
        _locomotion = locomotion ?? throw new ArgumentNullException(nameof(locomotion));
        _held = held ?? throw new ArgumentNullException(nameof(held));
        _fishing = fishing ?? throw new ArgumentNullException(nameof(fishing));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _acts = acts ?? throw new ArgumentNullException(nameof(acts));
        _attack = attack ?? throw new ArgumentNullException(nameof(attack));
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController.TryTriggerPrimaryAction"/>
    public bool TryAct(Vector2 aimWorldPosition)
    {
        // ADR-208 D9: in a contest the button drives the zone, and a press of it casts, swings and turns nothing.
        if (!_outbox.CanSend || _fishing.IsFighting || _locomotion.IsAboardNow() || _locomotion.IsRidingNow())
        {
            return false;
        }

        HeldItem held = _held.Read();
        if (_held.IsCooling(in held))
        {
            return false;
        }

        _acts.Turn(_attack.DirectionTo(aimWorldPosition, Vector2.UnitX));
        ItemArchetype? item = held.Item;

        // ADR-083: a rod pointed at water casts, and the same action reels the line in; on land it swings like any tool.
        if (item is not null && (item.Capabilities & ToolCapabilities.Fishing) != 0 &&
            _world.ChunkWorld is { } water && _fishing.TryAct(aimWorldPosition, water))
        {
            return false;
        }

        if (item is { Category: ItemCategory.Consumable })
        {
            if (_held.RefuseIdleRespec(item))
            {
                return false;
            }
        }
        else if (_held.IsActionLocked)
        {
            return false;
        }

        // ADR-033 amendment: a melee, tool or bare-hand whiff is free, so only the server knows whether an exhausted swing
        // connects (refused, the bar flashes from StaminaChangedEvent) or whiffs. A shot always pays, so it is refused here.
        if (item is { ProjectileSpeed: > 0f } && _locomotion.RefuseSwingWhileExhausted(item))
        {
            return false;
        }

        if (_held.RefuseShortOfMana(item))
        {
            return false;
        }

        _acts.BeginPrimaryAction();
        _attack.Swing(aimWorldPosition, held.Slot);
        _held.StartWait(item);
        return true;
    }
}
