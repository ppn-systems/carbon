// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Codex;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Water;
using Carbon.Contracts.Common.Characters;
using Carbon.Maps.Hydrology;
using Carbon.Progression.Modes;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Survival.Components;

namespace Carbon.Application.World.Creative;

/// <summary>What a change of mode or of flight does to one player (ADR-078). Called under the world lock.</summary>
internal sealed class CreativeSwitch(
    WorldSimulation simulation,
    CharacterProgressionService progression,
    CodexSender codex,
    ICharacterChanges characters,
    AchievementRecorder achievements,
    float entityRadius,
    uint playerLayer)
{
    /// <summary>Puts <paramref name="state"/> into <paramref name="standing"/>, whether it stood there already or not.</summary>
    public void ApplyLocked(PlayerState state, CreativeStanding standing)
    {
        bool wasCreative = state.IsCreative;
        this.SaveTraits(state, standing);

        if (standing.Creative)
        {
            simulation.Entities.SetComponent(state.Entity, new CreativeModeComponent(standing.Flying));
            this.Restore(state);
            if (standing.Flying)
            {
                state.WaterTier = WaterDepthTier.Dry;
                state.SwimState = SwimState.Walking;
            }
        }
        else if (simulation.Entities.HasComponent<CreativeModeComponent>(state.Entity))
        {
            _ = simulation.Entities.RemoveComponent<CreativeModeComponent>(state.Entity);
        }

        this.ShapeBody(state, standing.Flying);
        progression.RecomputeDerivedStats(state);
        state.IsStatsDirty = true;

        // Deeds done in Creative Mode do not count (ADR-108 D2).
        achievements.SetCreative(state.SourceCharacter.Id, standing.Creative);
        if (wasCreative != standing.Creative && state.Codex.IsHydrated)
        {
            codex.QueueStatusSyncLocked(state);
        }
    }

    private void SaveTraits(PlayerState state, CreativeStanding standing)
    {
        CharacterTraits traits = state.SourceCharacter.Flags;
        traits = standing.Creative ? (traits | CharacterTraits.CreativeMode) : (traits & ~CharacterTraits.CreativeMode);
        traits = standing.Flying ? (traits | CharacterTraits.CreativeFlying) : (traits & ~CharacterTraits.CreativeFlying);
        if (traits != state.SourceCharacter.Flags)
        {
            state.SourceCharacter = state.SourceCharacter with { Flags = traits };
            characters.MarkDirty(state, inventoryChanged: false);
        }
    }

    // Full health, vitals, needs and breath.
    private void Restore(PlayerState state)
    {
        if (simulation.Entities.HasHealth(state.Entity) && !state.IsDead)
        {
            HealthComponent health = simulation.Entities.GetHealth(state.Entity);
            if (health.Current < health.Max)
            {
                simulation.Entities.SetHealth(state.Entity, new HealthComponent(health.Max, health.Max));
                simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
            }
        }

        state.RefillVitals();
        if (simulation.Entities.HasComponent<NeedsComponent>(state.Entity))
        {
            ref NeedsComponent needs = ref simulation.Entities.GetComponent<NeedsComponent>(state.Entity);
            needs.Food = needs.FoodMax;
            needs.Rest = needs.RestMax;
        }

        OxygenService.RefillBreath(state);
    }

    private void ShapeBody(PlayerState state, bool flying)
    {
        Collider2D current = simulation.Entities.HasCollider(state.Entity)
            ? simulation.Entities.GetCollider(state.Entity)
            : new Collider2D(ColliderKind.Circle, entityRadius, false, playerLayer, uint.MaxValue);
        simulation.Entities.SetCollider(state.Entity, CreativeBody.ColliderFor(current, flying));

        JumpComponent jump = simulation.Entities.TryGetComponent(state.Entity, out JumpComponent existing) ? existing : default;
        if (CreativeBody.TryAdjustJump(ref jump, flying))
        {
            simulation.Entities.SetComponent(state.Entity, in jump);
        }
    }
}
