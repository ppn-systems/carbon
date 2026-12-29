// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Progression;

/// <summary>
/// What a player's gear, growth and race make of them (ADR-021): holds the progression tuning in use and recomputes the
/// derived stats from it. Called only under the world lock.
/// </summary>
internal sealed class DerivedStats
{
    private readonly WorldSimulation _simulation;
    private readonly WorldTables _tables;
    private ProgressionConfig _config;

    /// <summary>Initializes a new instance of the <see cref="DerivedStats"/> class.</summary>
    /// <param name="simulation">World simulation (player health components).</param>
    /// <param name="config">Initial progression tuning.</param>
    /// <param name="tables">The tables as they are when read.</param>
    public DerivedStats(WorldSimulation simulation, ProgressionConfig config, WorldTables tables)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    }

    /// <summary>Gets the progression tuning currently in use.</summary>
    public ProgressionConfig Config
    {
        get => Volatile.Read(ref _config);
        private set => Volatile.Write(ref _config, value);
    }

    /// <summary>Switches to a new tuning (hot reload) and recomputes the derived stats of <paramref name="players"/>.</summary>
    /// <param name="config">New tuning, or <see langword="null"/> to keep the current one (no-op).</param>
    /// <param name="players">Connected players.</param>
    public void Reconfigure(ProgressionConfig? config, IEnumerable<PlayerState> players)
    {
        ArgumentNullException.ThrowIfNull(players);
        if (config is null)
        {
            return;
        }

        this.Config = config;
        foreach (PlayerState state in players)
        {
            this.Recompute(state);
            state.IsStatsDirty = true;
        }
    }

    /// <summary>Recomputes <see cref="PlayerState.Stats"/> and clamps current health, mana and stamina to the new maxima.</summary>
    /// <param name="state">Player.</param>
    public void Recompute(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        this.Recompute(state, state.Session.SelectedHotbarSlot);
    }

    /// <summary>
    /// Takes <paramref name="hotbarSlot"/> into the hand (<see cref="TakeIntoHand"/>) and recomputes.
    /// </summary>
    /// <param name="state">Player.</param>
    /// <param name="hotbarSlot">The selected slot.</param>
    public void Recompute(PlayerState state, byte hotbarSlot)
    {
        ArgumentNullException.ThrowIfNull(state);
        this.TakeIntoHand(state, hotbarSlot);
        ItemRules itemRules = _tables.ItemRules;
        DerivedCharacterStats stats = CharacterStatCalculator.Compute(
            itemRules,
            this.Config,
            state.Inventory,
            state.Session.SelectedHotbarSlot,
            state.Progression,
            state.RaceModifiers);
        state.Stats = stats;
        state.StatsGear = GearSignature.Of(state);
        state.SetEnchants(EnchantProfile.Sum(itemRules, state.Inventory, state.Session.SelectedHotbarSlot));
        state.Gains.Follow(itemRules.Gems.Sum(itemRules, state.Inventory, state.Session.SelectedHotbarSlot));
        state.BlindnessWard = StatusEffects.StatusDurationWard.ResolveBlindnessReduction(
            state.Inventory,
            state.Session.SelectedHotbarSlot,
            itemRules.Items);
        if (_simulation.Entities.HasHealth(state.Entity))
        {
            HealthComponent hp = _simulation.Entities.GetHealth(state.Entity);
            // A dead player stays at 0 until they respawn (ADR-031); otherwise never drop below 1 on a recompute.
            HealthComponent target = state.IsDead ? hp : new HealthComponent(MathF.Max(1f, hp.Current), hp.Max);
            _simulation.Entities.SetHealth(state.Entity, HealthMath.WithMax(in target, stats.MaxHealth, preserveDead: state.IsDead));
            _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        }

        state.ClampVitalsToStats();
    }

    /// <summary>
    /// Takes <paramref name="hotbarSlot"/> into the hand with the tier of the tool it holds (0 for an empty slot or no
    /// tool), and computes no stats: for a change that the next tick's gear check recomputes for.
    /// </summary>
    /// <param name="state">Player.</param>
    /// <param name="hotbarSlot">The selected slot.</param>
    public void TakeIntoHand(PlayerState state, byte hotbarSlot)
    {
        ArgumentNullException.ThrowIfNull(state);
        byte heldTier = hotbarSlot < state.Inventory.Capacity &&
            state.Inventory.GetSlot(hotbarSlot) is { IsEmpty: false } held &&
            _tables.ItemRules.Items.TryGet(held.ItemId, out ItemArchetype? heldDef)
            ? heldDef.HarvestTier
            : (byte)0;
        if (state.Session.SelectedHotbarSlot != hotbarSlot || state.Session.SelectedHarvestTier != heldTier)
        {
            state.Session = state.Session with { SelectedHotbarSlot = hotbarSlot, SelectedHarvestTier = heldTier };
        }
    }
}
