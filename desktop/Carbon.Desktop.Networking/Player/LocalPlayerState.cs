// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.S2C;
using Carbon.Progression.Characters;
using Carbon.Progression.Serialization;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// Holds the client's replicated view of the local character (vitals, progression, needs, wallet, cooldowns, look)
/// so world entry, reconnect, and logout all transition the exact same state lifetime (audit SRP-7).
/// </summary>
internal sealed class LocalPlayerState
{
    private readonly List<ushort> _cooldownKeyScratch = new(8);
    private readonly List<KeyValuePair<ushort, float>> _graceCooldownScratch = new(8);
    private float _predictionGraceSeconds;
    private long _gold;
    private long _diamonds;
    private CharacterLook _look;

    public float Health { get; set; } = 100f;

    public float MaxHealth { get; set; } = 100f;

    public ushort Level { get; set; } = 1;

    public uint Experience { get; set; }

    public uint XpToNext { get; set; } = 100U;

    public float Mana { get; set; } = 80f;

    public float MaxMana { get; set; } = 80f;

    public float MaxStamina { get; set; } = 100f;

    public float Defense { get; set; } = 2f;

    public long Gold => Interlocked.Read(ref _gold);

    public long Diamonds => Interlocked.Read(ref _diamonds);

    public ulong WalletSequence { get; private set; }

    public bool HasWalletSync { get; private set; }

    public float Food { get; private set; } = 100f;

    public float MaxFood { get; private set; } = 100f;

    public byte HungerState { get; private set; }

    public float Malnutrition { get; private set; }

    public float Mood { get; private set; } = 50f;

    public bool FoodPoisoned { get; private set; }

    public float EatProgress { get; private set; } = -1f;

    public float Rest { get; private set; } = 100f;

    public float MaxRest { get; private set; } = 100f;

    public byte RestState { get; private set; }

    public RestMode RestMode { get; private set; }

    public HeroArchetypeClass Class { get; private set; } = HeroArchetypeClass.Vanguard;

    public CharacterTraits Traits { get; private set; } = CharacterTraits.None;

    internal void SetCreativeFlightOptimistic(bool isFlying)
    {
        if ((this.Traits & CharacterTraits.CreativeMode) == 0)
        {
            return;
        }

        this.Traits = isFlying
            ? (this.Traits | CharacterTraits.CreativeFlying)
            : (this.Traits & ~CharacterTraits.CreativeFlying);
    }

    public ushort UnspentStatPoints { get; private set; }

    public ushort UnspentSkillPoints { get; private set; } = 1;

    public CharacterLook Look
    {
        get => _look;
        set => _look = value;
    }

    public CharacterProgressionState Progression { get; } = new();

    public Dictionary<ushort, float> SkillCooldowns { get; } = new(8);

    /// <summary>Gets or sets the remaining shared active-skill cast lock in seconds.</summary>
    public float SkillActionLockRemaining { get; set; }

    /// <summary>Gets or sets the full duration of the current active-skill cast lock in seconds.</summary>
    public float SkillActionLockDuration { get; set; }

    /// <summary>Resets all local player fields to their pre-world defaults.</summary>
    public void Reset()
    {
        this.Health = 100f;
        this.MaxHealth = 100f;
        this.Level = 1;
        this.Experience = 0U;
        this.XpToNext = 100U;
        this.Mana = 80f;
        this.MaxMana = 80f;
        this.MaxStamina = 100f;
        this.Defense = 2f;
        this.ResetWalletAndNeeds();
        this.Class = HeroArchetypeClass.Vanguard;
        this.Traits = CharacterTraits.None;
        this.UnspentStatPoints = 0;
        this.UnspentSkillPoints = 1;
        _look = default;
        this.Progression.Clear();
        this.SkillCooldowns.Clear();
        this.SkillActionLockRemaining = 0f;
        this.SkillActionLockDuration = 0f;
    }

    /// <summary>Populates local character state from a <see cref="CharacterEnterWorld"/> response.</summary>
    public void ApplyEnterWorld(
        CharacterEnterWorld enter,
        Func<ushort, CharacterProgressionState, (ushort StatPoints, ushort SkillPoints)> resolveUnspentPoints,
        bool resetNeedsAndWallet)
    {
        ArgumentNullException.ThrowIfNull(enter);
        ArgumentNullException.ThrowIfNull(resolveUnspentPoints);

        if (resetNeedsAndWallet)
        {
            this.ResetWalletAndNeeds();
        }

        this.Level = Math.Max((ushort)1, enter.Level);
        this.Experience = enter.Experience;
        this.XpToNext = Math.Max(1U, enter.XpToNextLevel);
        this.Health = enter.CurrentHealth;
        this.MaxHealth = MathF.Max(1f, enter.MaxHealth);
        this.Mana = enter.CurrentMana;
        this.MaxMana = MathF.Max(1f, enter.MaxMana);
        this.MaxStamina = MathF.Max(1f, enter.MaxStamina);
        this.Defense = enter.Defense;
        this.Class = (HeroArchetypeClass)enter.ClassId;
        this.Traits = enter.Traits;
        this.SkillCooldowns.Clear();
        this.SkillActionLockRemaining = 0f;
        this.SkillActionLockDuration = 0f;
        _ = CharacterProgressionBinaryCodec.TryDeserializeInto(enter.ProgressionBlob.Span, this.Progression);
        if (enter.UnlockedSkillMask != 0UL)
        {
            this.Progression.SetUnlockedSkillMask(this.Progression.UnlockedSkillMask | (CharacterSkillMask)enter.UnlockedSkillMask);
        }

        (this.UnspentStatPoints, this.UnspentSkillPoints) = resolveUnspentPoints(this.Level, this.Progression);
        _ = CharacterLook.TryCreate(enter.RaceId, enter.BodyType, enter.AppearanceOptions, out _look);
    }

    /// <summary>Updates look and baseline health/level from a local <see cref="EntitySpawn"/> packet.</summary>
    public void ApplyLocalSpawn(EntitySpawn pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        this.Health = pkt.CurrentHealth;
        this.MaxHealth = pkt.MaxHealth > 0f ? pkt.MaxHealth : 100f;
        _ = CharacterLook.TryCreate(pkt.RaceId, pkt.BodyType, pkt.AppearanceOptions, out _look);
        this.Level = Math.Max((ushort)1, pkt.Level);
    }

    /// <summary>Applies an authoritative wallet update if its sequence is current, returning whether it was applied.</summary>
    public bool ApplyWalletSync(WalletSync pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        if (this.HasWalletSync && pkt.Sequence < this.WalletSequence)
        {
            return false;
        }

        this.HasWalletSync = true;
        this.WalletSequence = pkt.Sequence;
        _ = Interlocked.Exchange(ref _gold, Math.Max(0L, pkt.Gold));
        _ = Interlocked.Exchange(ref _diamonds, Math.Max(0L, pkt.Diamonds));
        return true;
    }

    /// <summary>Applies an authoritative <see cref="PlayerStatsSync"/> update and returns XP gained since the previous snapshot.</summary>
    public uint ApplyStatsSync(PlayerStatsSync pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);

        ushort prevLevel = this.Level;
        uint prevXp = this.Experience;
        uint xpGain = 0U;
        if (pkt.Level == prevLevel && pkt.Experience > prevXp)
        {
            xpGain = pkt.Experience - prevXp;
        }
        else if (pkt.Level > prevLevel)
        {
            uint prevThresh = this.XpToNext;
            xpGain = prevThresh - Math.Min(prevXp, prevThresh) + pkt.Experience;
        }

        bool inPredictionGrace = _predictionGraceSeconds > 0f;
        float prevMana = this.Mana;

        this.Level = Math.Max((ushort)1, pkt.Level);
        this.Experience = pkt.Experience;
        this.XpToNext = Math.Max(1U, pkt.XpToNextLevel);
        this.Health = pkt.CurrentHealth;
        this.MaxHealth = MathF.Max(1f, pkt.MaxHealth);
        this.Mana = inPredictionGrace ? MathF.Min(prevMana, pkt.CurrentMana) : pkt.CurrentMana;
        this.MaxMana = MathF.Max(1f, pkt.MaxMana);
        this.MaxStamina = MathF.Max(1f, pkt.MaxStamina);
        this.Defense = pkt.Defense;
        if (pkt.MaxFood > 0f)
        {
            this.Food = pkt.Food;
            this.MaxFood = pkt.MaxFood;
            this.HungerState = pkt.HungerState;
            this.Malnutrition = pkt.Malnutrition;
            this.Mood = pkt.Mood;
            this.FoodPoisoned = pkt.FoodPoisoned;
            this.EatProgress = pkt.EatProgress;
        }

        if (pkt.MaxRest > 0f)
        {
            this.Rest = pkt.Rest;
            this.MaxRest = pkt.MaxRest;
            this.RestState = pkt.RestState;
            this.RestMode = pkt.RestMode;
        }

        this.Traits = pkt.Traits;
        this.UnspentStatPoints = pkt.UnspentStatPoints;
        this.UnspentSkillPoints = pkt.UnspentSkillPoints;
        _ = CharacterProgressionBinaryCodec.TryDeserializeInto(pkt.ProgressionBlob.Span, this.Progression);
        this.Progression.SetUnlockedSkillMask(this.Progression.UnlockedSkillMask | pkt.UnlockedSkillMask);
        if (pkt.EquippedSkillIds.Length > 0)
        {
            ReadOnlySpan<ushort> eq = pkt.EquippedSkillIds.Span;
            int eqCount = Math.Min(eq.Length, CharacterProgressionState.MaxEquippedSkillSlots);
            for (int i = 0; i < eqCount; i++)
            {
                if (this.Progression.GetEquippedSkill(i) != eq[i])
                {
                    this.Progression.SetEquippedSkill(i, eq[i]);
                }
            }
        }

        _graceCooldownScratch.Clear();
        if (inPredictionGrace)
        {
            foreach (KeyValuePair<ushort, float> kvp in this.SkillCooldowns)
            {
                _graceCooldownScratch.Add(kvp);
            }
        }

        this.SkillCooldowns.Clear();
        float syncedLock = 0f;
        ReadOnlySpan<ushort> cdIds = pkt.CooldownSkillIds.Span;
        ReadOnlySpan<float> cdSecs = pkt.CooldownRemainingSeconds.Span;
        int cdLen = Math.Min(cdIds.Length, cdSecs.Length);
        for (int cIdx = 0; cIdx < cdLen; cIdx++)
        {
            if (cdSecs[cIdx] <= 0f)
            {
                continue;
            }

            if (cdIds[cIdx] == AbilityInputEncoding.ActionLockCooldownId)
            {
                syncedLock = cdSecs[cIdx];
            }
            else
            {
                this.SkillCooldowns[cdIds[cIdx]] = cdSecs[cIdx];
            }
        }

        if (syncedLock > 0f)
        {
            // Server has acknowledged an active cast: end prediction grace and trust authoritative lock/cooldowns.
            _predictionGraceSeconds = 0f;
            this.SkillActionLockRemaining = syncedLock;
            if (syncedLock > this.SkillActionLockDuration)
            {
                this.SkillActionLockDuration = syncedLock;
            }
        }
        else if (inPredictionGrace)
        {
            // Preserve recently predicted cooldowns & cast lock if this sync packet left the server before the cast arrived.
            for (int g = 0; g < _graceCooldownScratch.Count; g++)
            {
                (ushort gSkill, float gSec) = _graceCooldownScratch[g];
                if (!this.SkillCooldowns.ContainsKey(gSkill) && gSec > 0.05f)
                {
                    this.SkillCooldowns[gSkill] = gSec;
                }
            }
        }
        else
        {
            this.SkillActionLockRemaining = 0f;
            this.SkillActionLockDuration = 0f;
        }

        return xpGain;
    }

    /// <summary>Locally predicts mana regeneration toward <see cref="MaxMana"/>.</summary>
    public void RegenerateMana(float deltaSeconds, float manaRegenPerSecond = 6f)
    {
        if (deltaSeconds > 0f && this.Mana < this.MaxMana)
        {
            this.Mana = MathF.Min(this.MaxMana, this.Mana + (manaRegenPerSecond * deltaSeconds));
        }
    }

    /// <summary>Deducts <paramref name="cost"/> mana locally for action prediction.</summary>
    public void SpendMana(float cost)
    {
        if (cost > 0f)
        {
            this.Mana = MathF.Max(0f, this.Mana - cost);
        }
    }

    /// <summary>Applies local mana, cooldown, and cast-lock prediction with a short RTT grace window.</summary>
    public void RecordPredictedCast(ushort skillId, float cooldownSeconds, float lockSeconds, float manaCost)
    {
        this.SpendMana(manaCost);
        this.SkillCooldowns[skillId] = cooldownSeconds;
        this.SkillActionLockRemaining = lockSeconds;
        this.SkillActionLockDuration = lockSeconds;
        _predictionGraceSeconds = 0.30f;
    }

    /// <summary>Advances active client-predicted skill cooldown and cast-lock timers without allocating.</summary>
    public void TickCooldowns(float deltaSeconds)
    {
        if (deltaSeconds <= 0f)
        {
            return;
        }

        if (_predictionGraceSeconds > 0f)
        {
            _predictionGraceSeconds = MathF.Max(0f, _predictionGraceSeconds - deltaSeconds);
        }

        if (this.SkillActionLockRemaining > 0f)
        {
            float nextLock = this.SkillActionLockRemaining - deltaSeconds;
            if (nextLock <= 0f)
            {
                this.SkillActionLockRemaining = 0f;
                this.SkillActionLockDuration = 0f;
            }
            else
            {
                this.SkillActionLockRemaining = nextLock;
            }
        }

        if (this.SkillCooldowns.Count == 0)
        {
            return;
        }

        _cooldownKeyScratch.Clear();
        foreach (KeyValuePair<ushort, float> kvp in this.SkillCooldowns)
        {
            _cooldownKeyScratch.Add(kvp.Key);
        }

        for (int i = 0; i < _cooldownKeyScratch.Count; i++)
        {
            ushort skillId = _cooldownKeyScratch[i];
            float nextCd = this.SkillCooldowns[skillId] - deltaSeconds;
            if (nextCd <= 0f)
            {
                _ = this.SkillCooldowns.Remove(skillId);
            }
            else
            {
                this.SkillCooldowns[skillId] = nextCd;
            }
        }
    }

    internal void SetRegenStateForTesting(RestMode mode, byte restState, byte hungerState)
    {
        this.RestMode = mode;
        this.RestState = restState;
        this.HungerState = hungerState;
    }

    private void ResetWalletAndNeeds()
    {
        _ = Interlocked.Exchange(ref _gold, 0L);
        _ = Interlocked.Exchange(ref _diamonds, 0L);
        this.WalletSequence = 0UL;
        this.HasWalletSync = false;
        this.Food = 100f;
        this.MaxFood = 100f;
        this.HungerState = 0;
        this.Malnutrition = 0f;
        this.Mood = 50f;
        this.FoodPoisoned = false;
        this.EatProgress = -1f;
        this.Rest = 100f;
        this.MaxRest = 100f;
        this.RestState = 0;
        this.RestMode = RestMode.None;
    }
}
