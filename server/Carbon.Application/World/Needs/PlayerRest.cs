// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Players.Steps;
using Carbon.Application.World.StatusEffects;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Maps.Building.Beds;
using Carbon.Maps.Days;
using Carbon.Maps.Hydrology;
using Carbon.Progression.Quests;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Needs;

/// <summary>Sitting, sleeping and waking (ADR-018, ADR-206). Call under the world lock.</summary>
internal sealed class PlayerRest(
    WorldSimulation simulation,
    RestingPlaces places,
    StatusEffectService statusEffects,
    PlayerVehicles vehicles,
    HomeClaim home,
    PlayerDeeds deeds,
    string generatorKind) : ISleepEnd
{
    /// <summary>
    /// Starts resting (sleeping in a free bed within reach, otherwise sitting) or stands the player up. The player is one who
    /// is placed in the world and alive.
    /// </summary>
    /// <returns><see cref="OpStatus.Ok"/>, or <see cref="OpStatus.Forbidden"/> where nobody rests.</returns>
    public OpStatus TrySetLocked(PlayerState state, bool rest)
    {
        if (rest && this.IsUnableToRest(state))
        {
            return OpStatus.Forbidden;
        }

        if (!rest)
        {
            this.WakeLocked(state);
            return OpStatus.Ok;
        }

        this.LieOrSit(state);
        return OpStatus.Ok;
    }

    /// <summary>Stands a resting player up (no-op when awake).</summary>
    public void WakeLocked(PlayerState state)
    {
        if (state.RestMode == RestMode.None)
        {
            return;
        }

        if (state.RestMode is RestMode.Sleeping or RestMode.SleepingComfortable)
        {
            _ = statusEffects.TryGrantRested(state.Entity);
        }

        state.RestMode = RestMode.None;
        state.IsStatsDirty = true;
    }

    /// <summary>Stands up everyone whose rest this tick has made impossible.</summary>
    public void WakeDisturbedLocked(PlayerRegistry players)
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players.Everyone)
        {
            this.WakeIfDisturbedLocked(pair.Value);
        }
    }

    /// <summary>
    /// A sleeper whose bed was destroyed or deconstructed wakes up, as does anyone who took to water, boat, mount or the air.
    /// </summary>
    private void WakeIfDisturbedLocked(PlayerState state)
    {
        if ((state.RestMode != RestMode.None && this.IsUnableToRest(state)) ||
            (state.RestMode is RestMode.Sleeping or RestMode.SleepingComfortable &&
            !places.StillStands(state.RestBedTileX, state.RestBedTileY)))
        {
            this.WakeLocked(state);
        }
    }

    private bool IsUnableToRest(PlayerState state) => !RestRule.Allows(new RestCircumstances(
        generatorKind, state.SwimState >= SwimState.Swimming, vehicles.IsAboard(state), vehicles.IsRiding(state), state.IsCreativeFlying));

    private void LieOrSit(PlayerState state)
    {
        Vector2 pos = simulation.Entities.GetTransform(state.Entity).Position;
        BedChoice choice = places.Choose(state, pos);
        if (choice.Kind == BedChoiceKind.Free)
        {
            (int bedX, int bedY) = (choice.Bed.AnchorX, choice.Bed.AnchorY);
            state.RestMode = places.IsRoofed(bedX, bedY) ? RestMode.SleepingComfortable : RestMode.Sleeping;
            state.RestBedTileX = bedX;
            state.RestBedTileY = bedY;
            home.ClaimLocked(state, bedX, bedY);
            deeds.RecordQuestDeed(state, PlayerDeed.Sleep, places.IsInnBed(bedX, bedY) ? QuestGoalRules.InnBed : 0U);
        }
        else
        {
            state.RestMode = RestMode.Sitting;
        }

        // A swing clicked before sitting down does not stand the player up again.
        state.HasPendingAttack = false;
        state.HeldAttackSlot = -1;

        if (simulation.Entities.HasVelocity(state.Entity))
        {
            simulation.Entities.SetVelocity(state.Entity, new Velocity2D(0f, 0f, 5f));
        }

        state.IsStatsDirty = true;
    }
}
