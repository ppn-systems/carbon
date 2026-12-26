// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Enchanting;
using Carbon.Application.World.Needs;
using Carbon.Application.World.StatusEffects;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Survival.Components;

namespace Carbon.Application.World.Players;

/// <summary>
/// What one player gets back in a tick: mana, mended gear, the full vitals of god and creative mode, and then the needs.
/// Call under the world lock.
/// </summary>
internal sealed class PlayerRecovery(
    EnchantingService enchanting,
    WorldSimulation simulation,
    PlayerRest rest,
    NeedsActivityReport activity,
    StatusEffectService statusEffects,
    RoomComfort comfort,
    PlayerMeals meals)
{
    /// <summary>Runs after the move, which says whether the player sprints.</summary>
    public void StepLocked(PlayerState state, float dt, bool isSprinting)
    {
        state.RegenerateMana(dt);
        enchanting.MendEnchantedGearLocked(state, dt);
        if ((state.IsGodMode || state.IsCreative) && !state.IsDead)
        {
            this.Refill(state);
        }

        this.PrepareNeeds(state, isSprinting);
    }

    // The order is the needs step's: rest first, then what the player does, then what bears on it.
    private void PrepareNeeds(PlayerState state, bool isSprinting)
    {
        if (!simulation.Entities.HasComponent<NeedsComponent>(state.Entity))
        {
            return;
        }

        rest.WakeIfDisturbedLocked(state);
        activity.ReportLocked(state, isSprinting);
        statusEffects.MirrorPoisonIntoNeeds(state.Entity);
        comfort.ApplyRoomComfortLocked(state);
        meals.StopIfFoodMovedLocked(state);
    }

    private void Refill(PlayerState state)
    {
        if (simulation.Entities.HasHealth(state.Entity))
        {
            HealthComponent maxHp = simulation.Entities.GetHealth(state.Entity);
            if (maxHp.Current < maxHp.Max)
            {
                simulation.Entities.SetHealth(state.Entity, new HealthComponent(maxHp.Max, maxHp.Max));
                simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
            }
        }

        if (simulation.Entities.HasComponent<NeedsComponent>(state.Entity))
        {
            ref NeedsComponent needs = ref simulation.Entities.GetComponent<NeedsComponent>(state.Entity);
            needs.Food = needs.FoodMax;
            needs.Rest = needs.RestMax;
        }
    }
}
