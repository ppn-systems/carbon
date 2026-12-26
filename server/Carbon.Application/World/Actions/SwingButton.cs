// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Actions;

/// <summary>
/// The main button once the hand holds something that is not used up: it waits for the last swing, places a kit, or
/// attacks. Called only under the world lock.
/// </summary>
internal sealed class SwingButton(SwingCadence cadence, KitUse kits, WeaponAttackService weapons, WorldSimulation simulation)
{
    private readonly SwingCadence _cadence = cadence ?? throw new ArgumentNullException(nameof(cadence));
    private readonly KitUse _kits = kits ?? throw new ArgumentNullException(nameof(kits));
    private readonly WeaponAttackService _weapons = weapons ?? throw new ArgumentNullException(nameof(weapons));
    private readonly WorldSimulation _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));

    /// <summary>Returns whether the press has to stay pending.</summary>
    public bool Press(PlayerState state, in ItemSlot held)
    {
        if (!_cadence.IsReady(state))
        {
            return _cadence.TryHold(state);
        }

        if (!_kits.TryUse(state, in held))
        {
            Vector2 origin = _simulation.Entities.GetTransform(state.Entity).Position;
            _weapons.Attack(state, in held, origin, AimDirection.Of(origin, state.PendingAttackAim));
        }

        return false;
    }
}
