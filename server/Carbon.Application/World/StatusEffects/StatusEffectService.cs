// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Players.Ports;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.Presence;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Survival.Components;
using Carbon.Survival.Config;

namespace Carbon.Application.World.StatusEffects;

/// <summary>
/// The status effects players hold (ADR-029): one <see cref="StatusEffectBuffer"/> per player, ticked by
/// <see cref="StatusEffectSystem"/> inside the world tick, and every way an effect is put on or taken off it. Called only
/// from inside the world lock.
/// </summary>
internal sealed class StatusEffectService : IStatusBoard
{
    private readonly WorldSimulation _simulation;
    private readonly ushort _tickRate;
    private readonly StatusSaveCodec _saved;
    private ushort _poisonedEffectId;
    private bool _hasPoisonedEffect;
    private ushort _dungeonWardEffectId;
    private bool _hasDungeonWardEffect;

    /// <summary>Initializes a new instance of the <see cref="StatusEffectService"/> class and registers its system.</summary>
    public StatusEffectService(WorldSimulation simulation, ushort tickRate, StatusEffectCatalog? catalog, StatusSaveCodec saved)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _saved = saved ?? throw new ArgumentNullException(nameof(saved));
        _tickRate = tickRate;
        this.Catalog = catalog ?? StatusEffectLoader.ShippedDefaults();
        this.RefreshCachedDefinitions();
        _simulation.RegisterSystem(new StatusEffectSystem());
    }

    /// <summary>Gets the definitions in effect.</summary>
    public StatusEffectCatalog Catalog { get; private set; }

    /// <summary>Switches to new definitions (ADR-014 hot reload); running effects keep the values they were applied with.</summary>
    public void Reconfigure(StatusEffectCatalog catalog)
    {
        this.Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        this.RefreshCachedDefinitions();
    }

    /// <summary>Gives <paramref name="entity"/> its buffer, or returns the one it has.</summary>
    public StatusEffectBuffer Attach(Entity entity) =>
        _simulation.Entities.GetAttachmentStore<StatusEffectBuffer>().GetOrAdd(entity, static () => new StatusEffectBuffer());

    /// <summary>Gets the buffer of <paramref name="entity"/>, if it has one.</summary>
    public bool TryGetBuffer(Entity entity, out StatusEffectBuffer buffer)
    {
        if (_simulation.Entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(entity, out StatusEffectBuffer? found) && found is not null)
        {
            buffer = found;
            return true;
        }

        buffer = null!;
        return false;
    }

    /// <summary>
    /// Applies <paramref name="application"/> to a living entity, which gets its buffer if it has none; returns whether the
    /// buffer changed.
    /// </summary>
    public bool Apply(Entity target, in StatusApplication application)
    {
        ArgumentNullException.ThrowIfNull(application.Definition, nameof(application));
        if (!_simulation.Entities.IsAlive(target))
        {
            return false;
        }

        StatusEffectBuffer buffer = this.Attach(target);
        ActorVisualEffectMask beforeVisual = buffer.ActiveVisualMask;
        bool changed = StatusApplicationRule.Apply(buffer, in application, this.Catalog, _tickRate);
        this.MarkIfLookChanged(target, buffer, beforeVisual);
        return changed;
    }

    /// <summary>
    /// Applies one stack of <paramref name="definition"/>, as <see cref="Apply(Entity, in StatusApplication)"/> does.
    /// </summary>
    public bool Apply(
        Entity target,
        StatusEffectDefinition definition,
        Entity caster,
        StatusSource source,
        ushort sourceId,
        float durationSeconds = 0f,
        byte level = 1) =>
        this.Apply(target, new StatusApplication(definition, caster, source, sourceId, durationSeconds, Stacks: 1, level));

    /// <summary>Applies the effect with <paramref name="key"/> at <paramref name="level"/>; returns whether the buffer changed.</summary>
    public bool Apply(Entity target, string key, StatusSource source, ushort sourceId = 0, float durationSeconds = 0f, byte level = 1) =>
        this.Catalog.TryGetByKey(key, out StatusEffectDefinition definition) &&
        this.Apply(target, definition, Entity.Null, source, sourceId, durationSeconds, level: level);

    /// <summary>Returns <see langword="true"/> when <paramref name="entity"/> currently has an active <c>dungeon_ward</c> status.</summary>
    public bool HasDungeonWard(Entity entity) =>
        _hasDungeonWardEffect &&
        this.TryGetBuffer(entity, out StatusEffectBuffer buffer) &&
        buffer.Count > 0 &&
        buffer.TryGet(_dungeonWardEffectId, out _);

    /// <summary>Returns <see langword="true"/> when <paramref name="entity"/> currently has an active status matching <paramref name="effectKey"/>.</summary>
    public bool HasActiveKey(Entity entity, string effectKey) =>
        !string.IsNullOrEmpty(effectKey) &&
        this.Catalog.TryGetByKey(effectKey, out StatusEffectDefinition definition) &&
        this.TryGetBuffer(entity, out StatusEffectBuffer buffer) &&
        buffer.TryGet(definition.Id, out _);

    /// <summary>Removes the active status effect matching <paramref name="effectKey"/>; returns whether an effect was removed.</summary>
    public bool RemoveByKey(Entity entity, string effectKey)
    {
        if (string.IsNullOrEmpty(effectKey) ||
            !this.Catalog.TryGetByKey(effectKey, out StatusEffectDefinition definition) ||
            !this.TryGetBuffer(entity, out StatusEffectBuffer buffer))
        {
            return false;
        }

        ActorVisualEffectMask beforeVisual = buffer.ActiveVisualMask;
        bool removed = buffer.RemoveByEffectId(definition.Id);
        this.MarkIfLookChanged(entity, buffer, beforeVisual);

        return removed;
    }

    /// <summary>Removes what <paramref name="caster"/> put on <paramref name="entity"/>.</summary>
    public bool RemoveByCaster(Entity entity, Entity caster)
    {
        if (!this.TryGetBuffer(entity, out StatusEffectBuffer buffer))
        {
            return false;
        }

        ActorVisualEffectMask beforeVisual = buffer.ActiveVisualMask;
        bool removed = buffer.RemoveByCaster(caster);
        this.MarkIfLookChanged(entity, buffer, beforeVisual);

        return removed;
    }

    /// <summary>Removes every effect but those that survive death (ADR-187 D4).</summary>
    public void Clear(Entity entity)
    {
        if (this.TryGetBuffer(entity, out StatusEffectBuffer buffer))
        {
            ActorVisualEffectMask beforeVisual = buffer.ActiveVisualMask;
            buffer.Clear();
            this.MarkIfLookChanged(entity, buffer, beforeVisual);
        }
    }

    /// <summary>Replaces the effects of <paramref name="entity"/> with ones it held before (a duel's end).</summary>
    public void GiveBack(Entity entity, ReadOnlySpan<ActiveStatusEffect> effects)
    {
        if (!this.TryGetBuffer(entity, out StatusEffectBuffer buffer))
        {
            if (effects.IsEmpty)
            {
                return;
            }

            buffer = this.Attach(entity);
        }

        ActorVisualEffectMask beforeVisual = buffer.ActiveVisualMask;
        buffer.Restore(effects);
        this.MarkIfLookChanged(entity, buffer, beforeVisual);
    }

    /// <summary>Puts out every effect water removes (burning) while <paramref name="tier"/> is at least shallow (ADR-036 D9).</summary>
    /// <returns>Whether an effect was removed.</returns>
    public bool ExtinguishInWater(Entity entity, WaterDepthTier tier)
    {
        if (tier < WaterDepthTier.Shallow || !this.TryGetBuffer(entity, out StatusEffectBuffer buffer))
        {
            return false;
        }

        ActorVisualEffectMask beforeVisual = buffer.ActiveVisualMask;
        bool removed = buffer.RemoveExtinguishedByWater();
        this.MarkIfLookChanged(entity, buffer, beforeVisual);

        return removed;
    }

    /// <summary>
    /// Mirrors the remaining time of <c>poisoned</c> into the needs, so the needs poison penalties apply to every poison
    /// source (ADR-029 D6). Call before the simulation tick.
    /// </summary>
    public void MirrorPoisonIntoNeeds(Entity entity)
    {
        if (!_simulation.Entities.HasComponent<NeedsComponent>(entity))
        {
            return;
        }

        float seconds = 0f;
        if (_hasPoisonedEffect &&
            this.TryGetBuffer(entity, out StatusEffectBuffer buffer) &&
            buffer.TryGet(_poisonedEffectId, out ActiveStatusEffect active))
        {
            seconds = active.Time.RemainingTicks / (float)_tickRate;
        }

        _simulation.Entities.GetComponent<NeedsComponent>(entity).PoisonRemainingSeconds = seconds;
    }

    /// <summary>Runs the effects of an entity down by a stretch that was not ticked (ADR-200 D9).</summary>
    public void PassTime(Entity entity, long ticks)
    {
        if (this.TryGetBuffer(entity, out StatusEffectBuffer buffer))
        {
            ActorVisualEffectMask before = buffer.ActiveVisualMask;
            if (buffer.Pass(ticks))
            {
                this.MarkIfLookChanged(entity, buffer, before);
            }
        }
    }

    /// <summary>Grants the wake-up buff when the sleeper's rest reached the configured fraction.</summary>
    public bool TryGrantRested(Entity entity)
    {
        StatusEffectCatalog catalog = this.Catalog;
        return catalog.RestedEffect is { } rested &&
            _simulation.Entities.TryGetComponent(entity, out NeedsComponent needs) &&
            needs.RestFraction >= catalog.RestedMinRestFraction &&
            this.Apply(entity, rested, Entity.Null, StatusSource.Sleep, 0);
    }

    /// <summary>
    /// Restores saved effects at world entry (ADR-029 D8, ADR-073), read by <see cref="StatusSaveCodec.Read"/>. A saved
    /// duration never exceeds what one application lasts.
    /// </summary>
    public void Restore(Entity entity, string persisted, NeedsConfig needsConfig, bool persistedOnly = true)
    {
        ArgumentNullException.ThrowIfNull(needsConfig);
        _ = this.Attach(entity);
        List<SavedStatus> entries = _saved.Read(persisted, persistedOnly);
        for (int i = 0; i < entries.Count; i++)
        {
            SavedStatus saved = entries[i];
            float maxSeconds = MaxRestoreSeconds(saved.Definition, needsConfig);
            // The screenshot debug override (persistedOnly false) may hold an effect longer than one application lasts.
            float seconds = persistedOnly ? MathF.Min(saved.RemainingMs / 1000f, maxSeconds) : saved.RemainingMs / 1000f;
            _ = this.Apply(entity, new StatusApplication(
                saved.Definition,
                Entity.Null,
                StatusSource.None,
                SourceId: 0,
                seconds,
                saved.Stacks,
                saved.Level));
        }
    }

    private static float MaxRestoreSeconds(StatusEffectDefinition def, NeedsConfig needsConfig) =>
        string.Equals(def.Key, StatusEffectKeys.Poisoned, StringComparison.Ordinal)
            ? MathF.Max(def.DurationSeconds, needsConfig.PoisonDurationSeconds)
            : def.DurationSeconds;

    private void MarkIfLookChanged(Entity entity, StatusEffectBuffer buffer, ActorVisualEffectMask before)
    {
        if (buffer.ActiveVisualMask != before)
        {
            _simulation.MarkDirty(entity, EntityDirtyMask.Custom);
        }
    }

    private void RefreshCachedDefinitions()
    {
        _hasPoisonedEffect = this.Catalog.TryGetByKey(StatusEffectKeys.Poisoned, out StatusEffectDefinition poisoned);
        _poisonedEffectId = _hasPoisonedEffect ? poisoned.Id : (ushort)0;
        _hasDungeonWardEffect = this.Catalog.TryGetByKey(StatusEffectKeys.DungeonWard, out StatusEffectDefinition dungeonWard);
        _dungeonWardEffectId = _hasDungeonWardEffect ? dungeonWard.Id : (ushort)0;
    }
}
