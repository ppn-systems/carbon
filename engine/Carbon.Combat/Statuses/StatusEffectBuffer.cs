// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities;
using Carbon.Simulation.ECS;

namespace Carbon.Combat.Statuses;

/// <summary>
/// Per-entity container managing active buffs, debuffs, stacking rules (ADR-029 D3), crowd-control flags, and periodic
/// pulses. Entries are unmanaged structs in one array that only grows past its initial 8 slots.
/// </summary>
public sealed class StatusEffectBuffer : IReusableAttachment
{
    private ActiveStatusEffect[] _effects = new ActiveStatusEffect[8];
    private int _count;

    /// <summary>
    /// Gets the number of active status effects currently on this actor.
    /// </summary>
    public int Count => _count;

    /// <summary>
    /// Gets a counter bumped by every change the owner must be told about: an effect added, stacked, refreshed,
    /// replaced, expired or removed. Pulses and the countdown do not bump it.
    /// </summary>
    public uint Version { get; private set; }

    /// <summary>
    /// Gets or sets the health a percent effect counts from instead of the owner's maximum; 0 for everyone but an actor
    /// whose maximum grows with the crowd (ADR-102). Such a pulse never exceeds the blow that applied the effect.
    /// </summary>
    public float PercentHealthBase { get; set; }

    /// <summary>Gets or sets the damage of the latest blow on an owner with <see cref="PercentHealthBase"/>.</summary>
    public float LastBlow { get; set; }

    /// <summary>
    /// Computes the combined <see cref="CrowdControlMask"/> across all active status effects.
    /// </summary>
    public CrowdControlMask ActiveControlMask
    {
        get
        {
            CrowdControlMask mask = CrowdControlMask.None;
            for (int i = 0; i < _count; i++)
            {
                mask |= _effects[i].ControlMask;
            }

            return mask;
        }
    }

    /// <summary>
    /// Computes the combined <see cref="ActorVisualEffectMask"/> across all active status effects (ADR-067).
    /// </summary>
    public ActorVisualEffectMask ActiveVisualMask
    {
        get
        {
            ActorVisualEffectMask mask = ActorVisualEffectMask.None;
            for (int i = 0; i < _count; i++)
            {
                mask |= _effects[i].VisualMask;
            }

            return mask;
        }
    }

    /// <summary>
    /// Gets the movement speed scale: 0 while stunned or rooted, otherwise the product of every active
    /// <see cref="ActiveStatusEffect.MoveSpeedMultiplier"/>.
    /// </summary>
    public float MoveSpeedScale
    {
        get
        {
            float scale = 1f;
            for (int i = 0; i < _count; i++)
            {
                if ((_effects[i].ControlMask & (CrowdControlMask.Stunned | CrowdControlMask.Rooted)) != 0)
                {
                    return 0f;
                }

                scale *= _effects[i].MoveSpeedMultiplier;
            }

            return scale;
        }
    }

    /// <summary>Gets whether any active effect stuns.</summary>
    public bool IsStunned => (this.ActiveControlMask & CrowdControlMask.Stunned) != 0;

    /// <summary>Gets the product of every active <see cref="ActiveStatusEffect.HealthRegenMultiplier"/>.</summary>
    public float HealthRegenMultiplier
    {
        get
        {
            float scale = 1f;
            for (int i = 0; i < _count; i++)
            {
                scale *= _effects[i].HealthRegenMultiplier;
            }

            return scale;
        }
    }

    /// <summary>Gets the product of every active <see cref="ActiveStatusEffect.StaminaRegenMultiplier"/>.</summary>
    public float StaminaRegenMultiplier
    {
        get
        {
            float scale = 1f;
            for (int i = 0; i < _count; i++)
            {
                scale *= _effects[i].StaminaRegenMultiplier;
            }

            return scale;
        }
    }

    /// <summary>Gets the product of every active <see cref="ActiveStatusEffect.DamageDealtMultiplier"/> (weakness).</summary>
    public float DamageDealtMultiplier
    {
        get
        {
            float scale = 1f;
            for (int i = 0; i < _count; i++)
            {
                scale *= _effects[i].DamageDealtMultiplier;
            }

            return scale;
        }
    }

    /// <summary>
    /// Gets the product of every active <see cref="ActiveStatusEffect.ViewRadiusMultiplier"/> (blindness), never below
    /// <see cref="Config.StatusEffectDefinition.MinViewRadiusMultiplier"/>.
    /// </summary>
    public float ViewRadiusMultiplier
    {
        get
        {
            float scale = 1f;
            for (int i = 0; i < _count; i++)
            {
                scale *= _effects[i].ViewRadiusMultiplier;
            }

            return MathF.Max(Config.StatusEffectDefinition.MinViewRadiusMultiplier, scale);
        }
    }

    /// <summary>
    /// Gets a read-only span over active status effects.
    /// </summary>
    public ReadOnlySpan<ActiveStatusEffect> ActiveEffects => _effects.AsSpan(0, _count);

    /// <summary>
    /// Applies a new status effect, or merges it into the active entry with the same
    /// <see cref="ActiveStatusEffect.EffectId"/> according to <see cref="ActiveStatusEffect.Stacking"/> of the incoming effect.
    /// </summary>
    /// <param name="effect">Status effect specification to apply.</param>
    /// <returns><see langword="true"/> when the buffer changed; <see langword="false"/> when a weaker effect was ignored.</returns>
    public bool ApplyOrRefresh(in ActiveStatusEffect effect)
    {
        byte maxStacks = Math.Max((byte)1, effect.MaxStacks);
        for (int i = 0; i < _count; i++)
        {
            if (_effects[i].EffectId != effect.EffectId)
            {
                continue;
            }

            ActiveStatusEffect current = _effects[i];
            ActiveStatusEffect merged;
            byte level = Math.Max((byte)1, effect.Level);
            byte currentLevel = Math.Max((byte)1, current.Level);
            switch (effect.Stacking)
            {
                case StatusStacking.Refresh:
                    // ADR-036 D3: the same or a higher level refreshes (and upgrades); a lower one never cuts a higher one short.
                    if (level < currentLevel)
                    {
                        return false;
                    }

                    merged = WithPulseCountdown(effect with { Stacks = 1, MaxStacks = maxStacks, Level = level }, current.TicksUntilNextPulse);
                    break;
                case StatusStacking.Strongest:
                    if (level > currentLevel || (level == currentLevel && effect.Strength > current.Strength))
                    {
                        merged = WithPulseCountdown(effect with { Stacks = 1, MaxStacks = maxStacks, Level = level }, current.TicksUntilNextPulse);
                    }
                    else if (level == currentLevel && effect.Strength == current.Strength && effect.RemainingTicks > current.RemainingTicks)
                    {
                        merged = current with { RemainingTicks = effect.RemainingTicks, DurationTicks = effect.DurationTicks };
                    }
                    else
                    {
                        return false;
                    }

                    break;
                case StatusStacking.Stack:
                default:
                    // ADR-036 D3: every application adds a stack; the entry keeps the higher level and that level's values,
                    // so a weaker source never downgrades a stronger one and an upgrade never drops stacks.
                    byte nextStacks = (byte)Math.Min(maxStacks, current.Stacks + Math.Max((byte)1, effect.Stacks));
                    uint remaining = Math.Max(current.RemainingTicks, effect.RemainingTicks);
                    ActiveStatusEffect values = level >= currentLevel ? effect : current;
                    merged = current with
                    {
                        Caster = values.Caster,
                        ControlMask = values.ControlMask,
                        MagnitudePerStack = values.MagnitudePerStack,
                        RemainingTicks = remaining,
                        DurationTicks = Math.Max(remaining, Math.Max(effect.DurationTicks, current.DurationTicks)),
                        PulseIntervalTicks = values.PulseIntervalTicks,
                        Stacks = nextStacks,
                        MaxStacks = maxStacks,
                        IsDamage = values.IsDamage,
                        Lethal = values.Lethal,
                        MoveSpeedMultiplier = values.MoveSpeedMultiplier,
                        HealthRegenMultiplier = values.HealthRegenMultiplier,
                        StaminaRegenMultiplier = values.StaminaRegenMultiplier,
                        Source = values.Source,
                        SourceId = values.SourceId,
                        Level = Math.Max(level, currentLevel),
                        DamageDealtMultiplier = values.DamageDealtMultiplier,
                        ViewRadiusMultiplier = values.ViewRadiusMultiplier,
                        ExtinguishedByWater = values.ExtinguishedByWater,
                        IsPercentMaxHealth = values.IsPercentMaxHealth,
                        PulseCap = values.PulseCap,
                    };
                    break;
            }

            _effects[i] = merged;
            this.Version++;
            return true;
        }

        if (_count >= _effects.Length)
        {
            Array.Resize(ref _effects, _effects.Length * 2);
        }

        byte initialStacks = Math.Clamp(effect.Stacks, (byte)1, maxStacks);
        _effects[_count++] = WithPulseCountdown(effect with { Stacks = initialStacks, MaxStacks = maxStacks, Level = Math.Max((byte)1, effect.Level) }, 0);
        this.Version++;
        return true;
    }

    /// <summary>Gets the active entry for <paramref name="effectId"/>.</summary>
    /// <param name="effectId">Status effect identifier.</param>
    /// <param name="effect">The active entry when found.</param>
    /// <returns><see langword="true"/> when the effect is active.</returns>
    public bool TryGet(uint effectId, out ActiveStatusEffect effect)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_effects[i].EffectId == effectId)
            {
                effect = _effects[i];
                return true;
            }
        }

        effect = default;
        return false;
    }

    /// <summary>
    /// Removes the status effect matching <paramref name="effectId"/> if active.
    /// </summary>
    /// <param name="effectId">Status effect identifier.</param>
    /// <returns><see langword="true"/> if removed; otherwise, <see langword="false"/>.</returns>
    public bool RemoveByEffectId(uint effectId)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_effects[i].EffectId == effectId)
            {
                this.RemoveAt(i);
                return true;
            }
        }

        return false;
    }

    /// <summary>Removes every effect <paramref name="caster"/> put on the owner.</summary>
    /// <returns><see langword="true"/> when an effect was removed.</returns>
    public bool RemoveByCaster(Entity caster)
    {
        bool removed = false;
        for (int i = _count - 1; i >= 0; i--)
        {
            if (_effects[i].Caster == caster)
            {
                this.RemoveAt(i);
                removed = true;
            }
        }

        return removed;
    }

    /// <summary>
    /// Advances all active status effects by one fixed simulation tick, emitting periodic pulses into
    /// <paramref name="pulseBuffer"/> and expiring completed effects.
    /// </summary>
    /// <param name="owner">Entity owning this status buffer.</param>
    /// <param name="pulseBuffer">Caller-supplied span receiving periodic pulses triggered on this tick.</param>
    /// <param name="pulseCount">Output number of pulses written to <paramref name="pulseBuffer"/>.</param>
    public void AdvanceTick(Entity owner, Span<StatusPulseEvent> pulseBuffer, out int pulseCount)
    {
        pulseCount = 0;

        for (int i = _count - 1; i >= 0; i--)
        {
            ActiveStatusEffect effect = _effects[i];
            uint remaining = effect.RemainingTicks > 0 ? effect.RemainingTicks - 1 : 0;
            uint pulseTimer = effect.TicksUntilNextPulse;

            if (effect.PulseIntervalTicks > 0)
            {
                if (pulseTimer <= 1)
                {
                    if (pulseCount < pulseBuffer.Length)
                    {
                        pulseBuffer[pulseCount++] = new StatusPulseEvent(
                            effect.Caster,
                            owner,
                            effect.EffectId,
                            effect.MagnitudePerStack * effect.Stacks,
                            effect.IsDamage,
                            effect.Lethal,
                            Level: effect.Level,
                            IsPercentMaxHealth: effect.IsPercentMaxHealth,
                            Cap: effect.PulseCap);
                    }

                    pulseTimer = effect.PulseIntervalTicks;
                }
                else
                {
                    pulseTimer--;
                }
            }

            if (remaining == 0)
            {
                this.RemoveAt(i);
            }
            else
            {
                _effects[i] = effect with
                {
                    RemainingTicks = remaining,
                    TicksUntilNextPulse = pulseTimer
                };
            }
        }
    }

    /// <summary>Gets whether any active effect is one that water puts out.</summary>
    public bool HasExtinguishedByWater
    {
        get
        {
            for (int i = 0; i < _count; i++)
            {
                if (_effects[i].ExtinguishedByWater)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Removes every effect that water puts out (burning, ADR-036 D9).</summary>
    /// <returns><see langword="true"/> when an effect was removed.</returns>
    public bool RemoveExtinguishedByWater()
    {
        bool removed = false;
        for (int i = _count - 1; i >= 0; i--)
        {
            if (_effects[i].ExtinguishedByWater)
            {
                this.RemoveAt(i);
                removed = true;
            }
        }

        return removed;
    }

    /// <summary>Replaces every effect with <paramref name="effects"/>, taken earlier from <see cref="ActiveEffects"/>.</summary>
    /// <param name="effects">The effects to put back.</param>
    public void Restore(ReadOnlySpan<ActiveStatusEffect> effects)
    {
        if (effects.Length > _effects.Length)
        {
            Array.Resize(ref _effects, effects.Length);
        }

        effects.CopyTo(_effects);
        _count = effects.Length;
        this.Version++;
    }

    /// <summary>
    /// Removes all active status effects.
    /// </summary>
    public void Clear()
    {
        if (_count > 0)
        {
            _count = 0;
            this.Version++;
        }
    }

    /// <inheritdoc/>
    public void ResetForReuse()
    {
        _count = 0;
        this.Version = 0;
        this.PercentHealthBase = 0f;
        this.LastBlow = 0f;
        Array.Clear(_effects);
    }

    private static ActiveStatusEffect WithPulseCountdown(in ActiveStatusEffect effect, uint runningCountdown)
    {
        uint countdown = effect.TicksUntilNextPulse != 0 ? effect.TicksUntilNextPulse
            : runningCountdown != 0 ? runningCountdown
            : effect.PulseIntervalTicks;
        uint duration = effect.DurationTicks != 0 ? effect.DurationTicks : effect.RemainingTicks;
        return effect with { TicksUntilNextPulse = countdown, DurationTicks = duration };
    }

    private void RemoveAt(int index)
    {
        int last = _count - 1;
        if (index != last)
        {
            _effects[index] = _effects[last];
        }

        _count--;
        this.Version++;
    }
}
