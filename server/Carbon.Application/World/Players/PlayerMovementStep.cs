// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Boats;
using Carbon.Application.World.Mounts;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Stamina;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.World;
using Carbon.Survival.Stamina;

namespace Carbon.Application.World.Players;

/// <summary>
/// Turns one player's queued input into this tick's move: wake on input, what sprint costs, and the speed that boat,
/// saddle, needs and statuses leave. Call under the world lock.
/// </summary>
internal sealed class PlayerMovementStep(
    WorldSimulation simulation,
    StatusEffectService statusEffects,
    PlayerRest rest,
    BoatService boats,
    MountService mounts,
    StaminaService stamina,
    NeedsService needs)
{
    /// <summary>Queues the move and spends the stamina.</summary>
    /// <returns>Whether the player sprints this tick.</returns>
    public bool StepLocked(PlayerState state, float dt)
    {
        float statusMoveScale = statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer walking) ? walking.MoveSpeedScale : 1f;
        // ADR-097: a downed or waiting guild war fighter stands still.
        bool movementLocked = statusMoveScale <= 0f || state.Bout is { IsImmobile: true };

        bool inputMoving = false;
        bool wantsSprint = false;
        bool pendingJump = false;
        if (state.HasPendingInput)
        {
            inputMoving = state.PendingDirection.LengthSquared() > 1e-4f;
            pendingJump = !movementLocked && state.IsPendingJump;
            if (inputMoving || state.IsPendingJump)
            {
                rest.WakeLocked(state);
            }

            wantsSprint = !movementLocked && inputMoving && state.IsPendingSprint;
        }

        bool isMoving = !movementLocked && (inputMoving || BodyMotion.IsMoving(simulation, state));

        // ADR-094 D2/D3: on board there is no sprint, no jump and no swimming.
        float hullSpeed = boats.HullSpeedLocked(state);
        bool aboard = boats.IsAboardLocked(state);
        if (aboard)
        {
            wantsSprint = false;
            pendingJump = false;
            if (isMoving)
            {
                boats.StepBoatWearLocked(state, dt);
            }
        }

        // ADR-105 D3: no sprint in the saddle, so no stamina is spent; jumping stays.
        float mountSpeed = mounts.MountSpeedLocked(state);
        if (mountSpeed > 0f)
        {
            wantsSprint = false;
            if (isMoving)
            {
                mounts.StepMountWearLocked(state, dt);
            }
        }

        bool isSprinting = this.SpendStamina(state, dt, wantsSprint, aboard, isMoving);

        if (state.HasPendingInput)
        {
            // ADR-033: sprint drains stamina and is off while exhausted.
            float speed = movementLocked
                ? 0f
                : HeroPace.Speed(
                    state.IsCreativeFlying,
                    isSprinting,
                    mountSpeed,
                    state.Stats.MoveSpeedMultiplier,
                    state.IsCreative,
                    needs.GetMoveScale(state.Entity),
                    statusMoveScale);
            simulation.EnqueueCommand(SimulationCommand.MoveInput(
                state.Entity,
                state.PendingDirection,
                speed,
                pendingJump,
                hullSpeed));
            state.HasPendingInput = false;
            state.IsPendingJump = false;
        }

        return isSprinting;
    }

    /// <summary>Flies one who only looks on: no stamina, no load, nothing that could hold them (ADR-202 D11).</summary>
    public void GlideLocked(PlayerState state)
    {
        if (!state.HasPendingInput)
        {
            return;
        }

        float speed = HeroPace.Speed(flying: true, state.IsPendingSprint, mountSpeed: 0f, statsScale: 1f, creative: true, needsScale: 1f, statusScale: 1f);
        simulation.EnqueueCommand(SimulationCommand.MoveInput(state.Entity, state.PendingDirection, speed, jump: false, 0f));
        state.HasPendingInput = false;
        state.IsPendingJump = false;
    }

    private bool SpendStamina(PlayerState state, float dt, bool wantsSprint, bool aboard, bool isMoving)
    {
        float staminaRegenMult = (statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer statuses) ? statuses.StaminaRegenMultiplier : 1f)
            * state.Enchants.StaminaRegenScale;
        StaminaTickOutcome staminaStep = state.IsCreative
            ? new StaminaTickOutcome(wantsSprint, IsSwimStroking: false, IsDrained: false)
            : stamina.StepTick(
                state,
                dt,
                wantsSprint,
                isSwimming: !aboard && state.SwimState >= SwimState.Swimming,
                isMoving: isMoving,
                staminaRegenMult);
        if (state.IsCreative)
        {
            state.CurrentStamina = state.Stats.MaxStamina;
        }

        return staminaStep.IsSprinting;
    }
}
