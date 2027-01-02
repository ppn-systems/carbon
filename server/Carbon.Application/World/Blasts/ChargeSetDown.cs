// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Charges;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Time;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Blasts;

/// <summary>
/// Lights the charge in hand and sets it down on the tile aimed at (ADR-229 D1, D2; ADR-228 D8). A refused press keeps the
/// charge. Call under the world lock.
/// </summary>
internal sealed class ChargeSetDown(
    WorldTraits traits,
    WorldSimulation simulation,
    ChunkWorld2D ground,
    LitCharges charges,
    HeldItemUse held,
    CombatAnnouncer announcer,
    IWorldClock clock)
{
    /// <summary>Gets or sets what setting one down ends, as any blow does: rest and protection (ADR-124 D3).</summary>
    public required PlayerRousing Rousing { get; init; }

    /// <summary>Gets or sets world ticks per second.</summary>
    public required int TickRate { get; init; }

    public void SetDown(PlayerState state, ItemArchetype item, ItemChargeConfig charge, in ItemSlot slot)
    {
        // A town, the war, the tower and a rift take no charge; nor does a fighter of a duel or a war.
        if (traits.IsSafeZone || traits.IsWar || traits.IsArena || state.Bout is not null ||
            !charges.CanLight(state.SourceCharacter.Id))
        {
            return;
        }

        (int x, int y) = TileSpace.TileOf(state.PendingAttackAim, ground.TileSize);
        Vector2 hero = simulation.Entities.GetTransform(state.Entity).Position;
        if (ChargeSpotRule.Judge(ground, hero, x, y, charge.SetDownTiles + ChargeSpotRule.StepSlackTiles) != ChargeSpot.Free || !held.TryTakeOne(state))
        {
            return;
        }

        this.Rousing.Rouse(state);
        Vector2 at = TileSpace.Middle(x, y, ground.TileSize);
        ulong blastTick = clock.CurrentTick + (ulong)SimulationTicks.RoundedUp(charge.BurnSeconds, this.TickRate);
        charges.Light(new LitCharge(state.SourceCharacter.Id, at, blastTick, charge));

        held.Show(state, in slot, isMeal: false);
        held.Used(state, item.Id, inventoryChanged: true);
        announcer.QueueChargeLit(at, charge.ReachTiles, blastTick);
    }
}
