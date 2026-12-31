// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Application.World.Players.Ports;
using Carbon.Combat.Statuses;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Survival.Components;
using Carbon.Survival.Config;

namespace Carbon.Application.World.StatusEffects;

/// <summary>
/// The effects that are not applied but follow from the needs (ADR-029 D2): hungry, starving, tired and well fed. They
/// have no timer and are never in a buffer. Called only from inside the world lock.
/// </summary>
internal sealed class NeedsStatusEffects(WorldSimulation simulation, StatusEffectService statusEffects) : INeedsEffects
{
    /// <summary>Gets the health regeneration multiplier of the well-fed buff, 1 without it.</summary>
    public float HealthRegenMultiplier(Entity entity, NeedsConfig needsConfig) =>
        statusEffects.Catalog.GetDerived(StatusDerivation.WellFed) is { } wellFed &&
        simulation.Entities.TryGetComponent(entity, out NeedsComponent needs) &&
        IsWellFed(in needs, needsConfig)
            ? wellFed.HealthRegenMultiplier
            : 1f;

    /// <summary>
    /// Packs the derived conditions (hunger, fatigue, well fed) into one value, so replication can tell when they change
    /// without building the list.
    /// </summary>
    public int Signature(Entity entity, NeedsConfig needsConfig)
    {
        if (!simulation.Entities.TryGetComponent(entity, out NeedsComponent needs))
        {
            return 0;
        }

        int fatigue = needsConfig.RestEnabled ? (int)needs.Fatigue : 0;
        return (int)needs.Hunger | (fatigue << 4) | ((IsWellFed(in needs, needsConfig) ? 1 : 0) << 8);
    }

    /// <summary>Appends the derived effects of <paramref name="entity"/> to <paramref name="output"/>.</summary>
    public void Append(Entity entity, NeedsConfig needsConfig, List<StatusEffectEntry> output)
    {
        if (!simulation.Entities.TryGetComponent(entity, out NeedsComponent needs))
        {
            return;
        }

        switch (needs.Hunger)
        {
            case HungerState.Hungry:
                this.Add(output, StatusDerivation.Hungry, 1, 1f);
                break;
            case HungerState.UrgentlyHungry:
                this.Add(output, StatusDerivation.Hungry, 2, needsConfig.UrgentlyHungrySpeedScale);
                break;
            case HungerState.Starving:
                this.Add(output, StatusDerivation.Starving, 1, needsConfig.StarvingSpeedScale);
                break;
            case HungerState.Fed:
            default:
                break;
        }

        if (needsConfig.RestEnabled)
        {
            switch (needs.Fatigue)
            {
                case RestState.Tired:
                    this.Add(output, StatusDerivation.Tired, 1, 1f);
                    break;
                case RestState.VeryTired:
                    this.Add(output, StatusDerivation.Tired, 2, needsConfig.VeryTiredSpeedScale);
                    break;
                case RestState.Exhausted:
                    this.Add(output, StatusDerivation.Tired, 3, needsConfig.ExhaustedSpeedScale);
                    break;
                case RestState.Rested:
                default:
                    break;
            }
        }

        if (IsWellFed(in needs, needsConfig) && statusEffects.Catalog.GetDerived(StatusDerivation.WellFed) is { } wellFed)
        {
            this.Add(output, StatusDerivation.WellFed, 1, wellFed.HealthRegenMultiplier);
        }
    }

    private static bool IsWellFed(in NeedsComponent needs, NeedsConfig needsConfig) =>
        needs.Hunger == HungerState.Fed && needs.FoodMax > 0f && needs.FoodFraction >= needsConfig.FullThreshold;

    private void Add(List<StatusEffectEntry> output, StatusDerivation derivation, byte stacks, float magnitude)
    {
        if (statusEffects.Catalog.GetDerived(derivation) is { } definition)
        {
            output.Add(new StatusEffectEntry(definition.Id, Math.Min(stacks, definition.MaxStacks), 0U, 0U, magnitude, (byte)StatusSource.Needs, 0));
        }
    }
}
