// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Desktop.Networking.Player.Movement;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Networking.Player.Combat;

/// <summary>
/// The primary action: what the held item does where the player points. It refuses what the server would, predicts the
/// pose, and the server decides the rest.
/// </summary>
internal sealed class HandAction
{
    private readonly PacketOutbox _outbox;
    private readonly Func<bool> _isHandTaken;
    private readonly StaminaSession _stamina;
    private readonly HeldItemRules _held;
    private readonly Func<Vector2, bool> _tryFish;
    private readonly OwnActs _acts;
    private readonly AimedAttack _attack;

    /// <summary>Initializes the action.</summary>
    /// <remarks>
    /// <paramref name="isHandTaken"/> says whether a fight with a fish, a boat or the saddle has the hands;
    /// <paramref name="tryFish"/> casts or reels at a point, and returns false where there is no water.
    /// </remarks>
    public HandAction(
        PacketOutbox outbox,
        Func<bool> isHandTaken,
        StaminaSession stamina,
        HeldItemRules held,
        Func<Vector2, bool> tryFish,
        OwnActs acts,
        AimedAttack attack)
    {
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
        _isHandTaken = isHandTaken ?? throw new ArgumentNullException(nameof(isHandTaken));
        _stamina = stamina ?? throw new ArgumentNullException(nameof(stamina));
        _held = held ?? throw new ArgumentNullException(nameof(held));
        _tryFish = tryFish ?? throw new ArgumentNullException(nameof(tryFish));
        _acts = acts ?? throw new ArgumentNullException(nameof(acts));
        _attack = attack ?? throw new ArgumentNullException(nameof(attack));
    }

    /// <inheritdoc cref="Abstractions.World.Ports.IGameplayController.TryTriggerPrimaryAction"/>
    public bool TryAct(Vector2 aimWorldPosition)
    {
        // ADR-208 D9: in a contest the button drives the zone, and a press of it casts, swings and turns nothing.
        if (!_outbox.CanSend || _isHandTaken())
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
        if (item is not null && (item.Capabilities & ToolCapabilities.Fishing) != 0 && _tryFish(aimWorldPosition))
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
        if (item is { ProjectileSpeed: > 0f } && _stamina.RefuseSwingWhileExhausted(item))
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
