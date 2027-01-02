// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Core;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Time;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Blasts;

/// <summary>
/// Lights the charge in hand and throws it to the point aimed at (ADR-228 D5, D8). A refused throw keeps the charge. Call
/// under the world lock.
/// </summary>
internal sealed class ChargeThrow(
    WorldTraits traits,
    WorldSimulation simulation,
    ChunkWorld2D ground,
    LitCharges charges,
    HeldItemUse held,
    CombatAnnouncer announcer,
    IWorldClock clock)
{
    /// <summary>Gets or sets what a throw ends, as any blow does: rest and protection (ADR-124 D3).</summary>
    public required PlayerRousing Rousing { get; init; }

    /// <summary>Gets or sets world ticks per second.</summary>
    public required int TickRate { get; init; }

    public void Throw(PlayerState state, ItemArchetype item, ItemChargeConfig charge, in ItemSlot slot)
    {
        // A town, the war, the tower and a rift take no charge; nor does a fighter of a duel or a war.
        if (traits.IsSafeZone || traits.IsWar || traits.IsArena || state.Bout is not null ||
            !charges.CanLight(state.SourceCharacter.Id) || !held.TryTakeOne(state))
        {
            return;
        }

        this.Rousing.Rouse(state);
        Vector2 from = simulation.Entities.GetTransform(state.Entity).Position;
        Vector2 toAim = state.PendingAttackAim - from;
        float distance = MathF.Min(toAim.Length(), charge.ThrowTiles * ground.TileSize);
        Vector2 at = AimLanding.GroundPoint(ground.Physics, from, AimDirection.Of(from, state.PendingAttackAim), distance);
        ulong blastTick = clock.CurrentTick + (ulong)SimulationTicks.RoundedUp(charge.BurnSeconds, this.TickRate);
        charges.Light(new LitCharge(state.SourceCharacter.Id, at, blastTick, charge));

        held.Show(state, PlayerAct.Swing, in slot);
        held.Used(state, item.Id, inventoryChanged: true);
        announcer.QueueChargeLit(from, at, charge.ReachTiles, blastTick);
    }
}
