// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// The waits of the hero's skills and the lock they share: told by the server, predicted on a cast, joined, and counted
/// down.
/// </summary>
/// <param name="gate">The world lock, taken by what the HUD reads.</param>
internal sealed class SkillWaits(Lock gate) : ISkillWaitsView
{
    private const float GraceSeconds = 0.30f;

    private readonly List<ushort> _keyScratch = new(8);
    private readonly List<KeyValuePair<ushort, float>> _graceScratch = new(8);
    private readonly Lock _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    private float _graceSeconds;

    public Dictionary<ushort, float> Cooldowns { get; } = new(8);

    /// <summary>Gets the remaining shared active-skill cast lock in seconds.</summary>
    public float LockRemaining { get; private set; }

    /// <summary>Gets the full duration of the current active-skill cast lock in seconds.</summary>
    public float LockDuration { get; private set; }

    /// <summary>Gets whether the lock still holds back the next action; its last 0.02 s let one through.</summary>
    public bool IsLocked => this.LockRemaining > 0.02f;

    /// <summary>Gets whether a predicted cast may not have reached the server yet.</summary>
    public bool InGrace => _graceSeconds > 0f;

    float ISkillWaitsView.LockRemaining
    {
        get
        {
            lock (_gate)
            {
                return this.LockRemaining;
            }
        }
    }

    float ISkillWaitsView.LockDuration
    {
        get
        {
            lock (_gate)
            {
                return this.LockDuration;
            }
        }
    }

    /// <inheritdoc/>
    public float Cooldown(ushort skillId)
    {
        lock (_gate)
        {
            return this.Cooldowns.TryGetValue(skillId, out float seconds) ? seconds : 0f;
        }
    }

    /// <summary>Forgets the waits; a hero asking to enter is told its own.</summary>
    public void Forget()
    {
        this.Cooldowns.Clear();
        this.LockRemaining = 0f;
        this.LockDuration = 0f;
        _graceSeconds = 0f;
    }

    /// <summary>Starts the wait and the lock of a cast the server has not told yet, with a short round-trip grace.</summary>
    public void Predict(ushort skillId, float cooldownSeconds, float lockSeconds)
    {
        this.Cooldowns[skillId] = cooldownSeconds;
        this.LockRemaining = lockSeconds;
        this.LockDuration = lockSeconds;
        _graceSeconds = GraceSeconds;
    }

    /// <summary>Joins the waits the server told with the predicted ones.</summary>
    public void Take(PlayerStatsChangedEvent stats)
    {
        bool inGrace = this.InGrace;

        // A push may have left the server before the drink reached it, so the longer of its wait and the client's own holds.
        float potionWait = this.Cooldowns.GetValueOrDefault(ItemUseRules.PotionWaitId);
        _graceScratch.Clear();
        if (inGrace)
        {
            foreach (KeyValuePair<ushort, float> kvp in this.Cooldowns)
            {
                _graceScratch.Add(kvp);
            }
        }

        float toldLock = this.Replace(stats);
        if (potionWait > this.Cooldowns.GetValueOrDefault(ItemUseRules.PotionWaitId))
        {
            this.Cooldowns[ItemUseRules.PotionWaitId] = potionWait;
        }

        if (toldLock > 0f)
        {
            // Server has acknowledged an active cast: end prediction grace and trust authoritative lock/cooldowns.
            _graceSeconds = 0f;
            this.LockRemaining = toldLock;
            this.LockDuration = MathF.Max(this.LockDuration, toldLock);
        }
        else if (inGrace)
        {
            // Preserve recently predicted cooldowns & cast lock if this sync packet left the server before the cast arrived.
            foreach ((ushort skill, float seconds) in _graceScratch)
            {
                if (!this.Cooldowns.ContainsKey(skill) && seconds > 0.05f)
                {
                    this.Cooldowns[skill] = seconds;
                }
            }
        }
        else
        {
            this.LockRemaining = 0f;
            this.LockDuration = 0f;
        }
    }

    /// <summary>Advances the waits and the lock without allocating.</summary>
    public void Tick(float deltaSeconds)
    {
        if (deltaSeconds <= 0f)
        {
            return;
        }

        if (_graceSeconds > 0f)
        {
            _graceSeconds = MathF.Max(0f, _graceSeconds - deltaSeconds);
        }

        if (this.LockRemaining > 0f)
        {
            float nextLock = this.LockRemaining - deltaSeconds;
            if (nextLock <= 0f)
            {
                this.LockRemaining = 0f;
                this.LockDuration = 0f;
            }
            else
            {
                this.LockRemaining = nextLock;
            }
        }

        if (this.Cooldowns.Count == 0)
        {
            return;
        }

        _keyScratch.Clear();
        foreach (KeyValuePair<ushort, float> kvp in this.Cooldowns)
        {
            _keyScratch.Add(kvp.Key);
        }

        for (int i = 0; i < _keyScratch.Count; i++)
        {
            ushort skillId = _keyScratch[i];
            float next = this.Cooldowns[skillId] - deltaSeconds;
            if (next <= 0f)
            {
                _ = this.Cooldowns.Remove(skillId);
            }
            else
            {
                this.Cooldowns[skillId] = next;
            }
        }
    }

    // Takes the told waits in place of the kept ones and gets the told lock, which is not a skill's wait.
    private float Replace(PlayerStatsChangedEvent stats)
    {
        this.Cooldowns.Clear();
        float toldLock = 0f;
        ReadOnlySpan<ushort> ids = stats.CooldownSkillIds.Span;
        ReadOnlySpan<float> seconds = stats.CooldownRemainingSeconds.Span;
        int count = Math.Min(ids.Length, seconds.Length);
        for (int i = 0; i < count; i++)
        {
            if (seconds[i] <= 0f)
            {
                continue;
            }

            if (ids[i] == AbilityInputEncoding.ActionLockCooldownId)
            {
                toldLock = seconds[i];
            }
            else
            {
                this.Cooldowns[ids[i]] = seconds[i];
            }
        }

        return toldLock;
    }
}
