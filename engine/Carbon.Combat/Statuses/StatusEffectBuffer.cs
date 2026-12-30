// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.Components;
using Carbon.Contracts.Entities.Presence;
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

    /// <summary>Gets the number of effects on this actor.</summary>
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

    /// <summary>Gets the crowd control of all effects together.</summary>
    public CrowdControlMask ActiveControlMask => StatusFold.ControlMaskOf(this.ActiveEffects);

    /// <summary>Gets the look of all effects together (ADR-067).</summary>
    public ActorVisualEffectMask ActiveVisualMask => StatusFold.VisualMaskOf(this.ActiveEffects);

    /// <summary>Gets whether any active effect stuns.</summary>
    public bool IsStunned => (this.ActiveControlMask & CrowdControlMask.Stunned) != 0;

    /// <summary>Gets the movement speed scale: 0 while stunned or rooted.</summary>
    public float MoveSpeedScale => StatusFold.Of(this.ActiveEffects).MoveSpeed;

    /// <summary>Gets the out-of-combat health regeneration multiplier.</summary>
    public float HealthRegenMultiplier => StatusFold.Of(this.ActiveEffects).HealthRegen;

    /// <summary>Gets the stamina regeneration multiplier.</summary>
    public float StaminaRegenMultiplier => StatusFold.Of(this.ActiveEffects).StaminaRegen;

    /// <summary>Gets the multiplier on damage the owner deals (weakness).</summary>
    public float DamageDealtMultiplier => StatusFold.Of(this.ActiveEffects).DamageDealt;

    /// <summary>Gets the multiplier on the owner's view radius (blindness).</summary>
    public float ViewRadiusMultiplier => StatusFold.Of(this.ActiveEffects).ViewRadius;

    /// <summary>Gets the active effects.</summary>
    public ReadOnlySpan<ActiveStatusEffect> ActiveEffects => _effects.AsSpan(0, _count);

    /// <summary>Gets whether any active effect is one that water puts out.</summary>
    public bool HasExtinguishedByWater => StatusFold.AnyExtinguishedByWater(this.ActiveEffects);

    /// <summary>
    /// Adds <paramref name="effect"/>, or merges it into the active entry with the same id by
    /// <see cref="StatusMergeRule"/>.
    /// </summary>
    /// <returns><see langword="true"/> when the set changed; <see langword="false"/> when a weaker effect was ignored.</returns>
    public bool ApplyOrRefresh(in ActiveStatusEffect effect)
    {
        int index = this.IndexOf(effect.EffectId);
        if (index >= 0)
        {
            if (!StatusMergeRule.TryMerge(in _effects[index], in effect, out ActiveStatusEffect merged))
            {
                return false;
            }

            _effects[index] = Started(in merged);
        }
        else
        {
            if (_count >= _effects.Length)
            {
                Array.Resize(ref _effects, _effects.Length * 2);
            }

            byte maxStacks = Math.Max((byte)1, effect.MaxStacks);
            byte stacks = Math.Clamp(effect.Stacks, (byte)1, maxStacks);
            _effects[_count++] = Started(effect with { Stacks = stacks, MaxStacks = maxStacks });
        }

        this.Version++;
        return true;
    }

    /// <summary>Gets the active entry for <paramref name="effectId"/>.</summary>
    /// <returns><see langword="true"/> when the effect is active.</returns>
    public bool TryGet(uint effectId, out ActiveStatusEffect effect)
    {
        int index = this.IndexOf(effectId);
        effect = index >= 0 ? _effects[index] : default;
        return index >= 0;
    }

    /// <summary>Removes the effect <paramref name="effectId"/> if active.</summary>
    /// <returns><see langword="true"/> when it was active.</returns>
    public bool RemoveByEffectId(uint effectId)
    {
        int index = this.IndexOf(effectId);
        if (index >= 0)
        {
            this.RemoveAt(index);
        }

        return index >= 0;
    }

    /// <summary>Removes every effect <paramref name="caster"/> put on the owner.</summary>
    /// <returns><see langword="true"/> when an effect was removed.</returns>
    public bool RemoveByCaster(Entity caster) =>
        this.RemoveWhere(caster, static (in effect, by) => effect.Origin.Caster == by);

    /// <summary>Removes every effect that water puts out (burning, ADR-036 D9).</summary>
    /// <returns><see langword="true"/> when an effect was removed.</returns>
    public bool RemoveExtinguishedByWater() =>
        this.RemoveWhere(Entity.Null, static (in effect, _) => effect.Values.ExtinguishedByWater);

    /// <summary>
    /// Advances every effect by one simulation tick, writing the pulses due into <paramref name="pulseBuffer"/> and
    /// removing the effects that ran out.
    /// </summary>
    /// <param name="owner">Entity owning this set.</param>
    /// <param name="pulseBuffer">Receives the pulses of this tick.</param>
    /// <param name="pulseCount">Number of pulses written.</param>
    public void AdvanceTick(Entity owner, Span<StatusPulseEvent> pulseBuffer, out int pulseCount)
    {
        pulseCount = 0;
        for (int i = _count - 1; i >= 0; i--)
        {
            ref ActiveStatusEffect effect = ref _effects[i];
            StatusTimer time = effect.Time.Advance(effect.Values.Pulse.IntervalTicks, out bool pulses);
            if (pulses && pulseCount < pulseBuffer.Length)
            {
                pulseBuffer[pulseCount++] = StatusPulseEvent.Of(in effect, owner);
            }

            if (time.RemainingTicks == 0)
            {
                this.RemoveAt(i);
            }
            else
            {
                effect.Time = time;
            }
        }
    }

    /// <summary>
    /// Lets <paramref name="ticks"/> pass at once over every effect, as over a night that was slept (ADR-200 D9): the ones
    /// that run out are removed, and none pulses.
    /// </summary>
    /// <returns>Whether there was an effect.</returns>
    public bool Pass(long ticks)
    {
        if (_count == 0 || ticks <= 0)
        {
            return false;
        }

        for (int i = _count - 1; i >= 0; i--)
        {
            ref ActiveStatusEffect effect = ref _effects[i];
            if (effect.Time.RemainingTicks <= ticks)
            {
                this.RemoveAt(i);
            }
            else
            {
                effect.Time = effect.Time with { RemainingTicks = effect.Time.RemainingTicks - (uint)ticks };
            }
        }

        this.Version++;
        return true;
    }

    /// <summary>Replaces every effect with <paramref name="effects"/>, taken earlier from <see cref="ActiveEffects"/>.</summary>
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

    /// <summary>Removes every effect but those that survive death (ADR-187 D4).</summary>
    public void Clear() =>
        _ = this.RemoveWhere(Entity.Null, static (in effect, _) => !effect.Values.SurvivesDeath);

    /// <inheritdoc/>
    public void ResetForReuse()
    {
        _count = 0;
        this.Version = 0;
        this.PercentHealthBase = 0f;
        this.LastBlow = 0f;
        Array.Clear(_effects);
    }

    // An entry that has no countdown or full duration yet takes the ones it starts with.
    private static ActiveStatusEffect Started(in ActiveStatusEffect effect)
    {
        StatusTimer time = effect.Time;
        uint countdown = time.TicksUntilNextPulse != 0 ? time.TicksUntilNextPulse : effect.Values.Pulse.IntervalTicks;
        uint duration = time.DurationTicks != 0 ? time.DurationTicks : time.RemainingTicks;
        return effect with { Time = time with { TicksUntilNextPulse = countdown, DurationTicks = duration } };
    }

    private int IndexOf(uint effectId)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_effects[i].EffectId == effectId)
            {
                return i;
            }
        }

        return -1;
    }

    private bool RemoveWhere(Entity caster, Condition matches)
    {
        bool removed = false;
        for (int i = _count - 1; i >= 0; i--)
        {
            if (matches(in _effects[i], caster))
            {
                this.RemoveAt(i);
                removed = true;
            }
        }

        return removed;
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

    private delegate bool Condition(in ActiveStatusEffect effect, Entity caster);
}
