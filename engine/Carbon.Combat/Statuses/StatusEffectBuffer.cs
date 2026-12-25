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
                mask |= _effects[i].Values.ControlMask;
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
                mask |= _effects[i].Values.VisualMask;
            }

            return mask;
        }
    }

    /// <summary>
    /// Gets the movement speed scale: 0 while stunned or rooted, otherwise the product of every active
    /// <see cref="StatusModifiers.MoveSpeed"/>.
    /// </summary>
    public float MoveSpeedScale
    {
        get
        {
            float scale = 1f;
            for (int i = 0; i < _count; i++)
            {
                if ((_effects[i].Values.ControlMask & (CrowdControlMask.Stunned | CrowdControlMask.Rooted)) != 0)
                {
                    return 0f;
                }

                scale *= _effects[i].Values.Modifiers.MoveSpeed;
            }

            return scale;
        }
    }

    /// <summary>Gets whether any active effect stuns.</summary>
    public bool IsStunned => (this.ActiveControlMask & CrowdControlMask.Stunned) != 0;

    /// <summary>Gets the product of every active <see cref="StatusModifiers.HealthRegen"/>.</summary>
    public float HealthRegenMultiplier
    {
        get
        {
            float scale = 1f;
            for (int i = 0; i < _count; i++)
            {
                scale *= _effects[i].Values.Modifiers.HealthRegen;
            }

            return scale;
        }
    }

    /// <summary>Gets the product of every active <see cref="StatusModifiers.StaminaRegen"/>.</summary>
    public float StaminaRegenMultiplier
    {
        get
        {
            float scale = 1f;
            for (int i = 0; i < _count; i++)
            {
                scale *= _effects[i].Values.Modifiers.StaminaRegen;
            }

            return scale;
        }
    }

    /// <summary>Gets the product of every active <see cref="StatusModifiers.DamageDealt"/> (weakness).</summary>
    public float DamageDealtMultiplier
    {
        get
        {
            float scale = 1f;
            for (int i = 0; i < _count; i++)
            {
                scale *= _effects[i].Values.Modifiers.DamageDealt;
            }

            return scale;
        }
    }

    /// <summary>
    /// Gets the product of every active <see cref="StatusModifiers.ViewRadius"/> (blindness), never below
    /// <see cref="Config.StatusEffectDefinition.MinViewRadiusMultiplier"/>.
    /// </summary>
    public float ViewRadiusMultiplier
    {
        get
        {
            float scale = 1f;
            for (int i = 0; i < _count; i++)
            {
                scale *= _effects[i].Values.Modifiers.ViewRadius;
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
            byte level = effect.Values.Level;
            byte currentLevel = current.Values.Level;
            switch (effect.Stacking)
            {
                case StatusStacking.Refresh:
                    // ADR-036 D3: the same or a higher level refreshes (and upgrades); a lower one never cuts a higher one short.
                    if (level < currentLevel)
                    {
                        return false;
                    }

                    merged = WithPulseCountdown(effect with { Stacks = 1, MaxStacks = maxStacks }, current.Time.TicksUntilNextPulse);
                    break;
                case StatusStacking.Strongest:
                    if (level > currentLevel || (level == currentLevel && effect.Values.Strength > current.Values.Strength))
                    {
                        merged = WithPulseCountdown(effect with { Stacks = 1, MaxStacks = maxStacks }, current.Time.TicksUntilNextPulse);
                    }
                    else if (level == currentLevel && effect.Values.Strength == current.Values.Strength &&
                        effect.Time.RemainingTicks > current.Time.RemainingTicks)
                    {
                        merged = current with
                        {
                            Time = current.Time with { RemainingTicks = effect.Time.RemainingTicks, DurationTicks = effect.Time.DurationTicks },
                        };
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
                    uint remaining = Math.Max(current.Time.RemainingTicks, effect.Time.RemainingTicks);
                    ActiveStatusEffect winner = level >= currentLevel ? effect : current;
                    merged = current with
                    {
                        Values = winner.Values,
                        Origin = winner.Origin,
                        Time = current.Time with
                        {
                            RemainingTicks = remaining,
                            DurationTicks = Math.Max(remaining, Math.Max(effect.Time.DurationTicks, current.Time.DurationTicks)),
                        },
                        Stacks = nextStacks,
                        MaxStacks = maxStacks,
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
        _effects[_count++] = WithPulseCountdown(effect with { Stacks = initialStacks, MaxStacks = maxStacks }, 0);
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
            if (_effects[i].Origin.Caster == caster)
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
            StatusPulse pulse = effect.Values.Pulse;
            StatusTimer time = effect.Time.Advance(pulse.IntervalTicks, out bool pulses);
            if (pulses && pulseCount < pulseBuffer.Length)
            {
                pulseBuffer[pulseCount++] = new StatusPulseEvent(
                    effect.Origin.Caster,
                    owner,
                    effect.EffectId,
                    pulse.MagnitudePerStack * effect.Stacks,
                    pulse.Lethal,
                    Level: effect.Values.Level,
                    IsPercentMaxHealth: pulse.IsPercentMaxHealth,
                    Cap: effect.Origin.PulseCap);
            }

            if (time.RemainingTicks == 0)
            {
                this.RemoveAt(i);
            }
            else
            {
                _effects[i] = effect with { Time = time };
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
                if (_effects[i].Values.ExtinguishedByWater)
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
            if (_effects[i].Values.ExtinguishedByWater)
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
        StatusTimer time = effect.Time;
        uint countdown = time.TicksUntilNextPulse != 0 ? time.TicksUntilNextPulse
            : runningCountdown != 0 ? runningCountdown
            : effect.Values.Pulse.IntervalTicks;
        uint duration = time.DurationTicks != 0 ? time.DurationTicks : time.RemainingTicks;
        return effect with { Time = time with { TicksUntilNextPulse = countdown, DurationTicks = duration } };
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
