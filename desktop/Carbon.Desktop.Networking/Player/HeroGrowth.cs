// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Skills;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Progression.Characters;
using Carbon.Progression.Serialization;

namespace Carbon.Desktop.Networking.Player;

/// <summary>Who the hero is and what it has grown into: class, traits, progression with its training, and look.</summary>
internal sealed class HeroGrowth
{
    private CharacterLook _look;

    /// <summary>Initializes a hero the server has said nothing of.</summary>
    public HeroGrowth() => this.Reset();

    public HeroArchetypeClass Class { get; private set; }

    public CharacterTraits Traits { get; private set; }

    /// <summary>Gets whether the hero builds and moves freely.</summary>
    public bool IsCreative => (this.Traits & CharacterTraits.CreativeMode) != 0;

    /// <summary>Gets whether a creative hero is flying.</summary>
    public bool IsCreativeFlying => this.IsCreative && (this.Traits & CharacterTraits.CreativeFlying) != 0;

    public CharacterProgressionState Progression { get; } = new();

    public ushort TrainingSkillId => this.Progression.TrainingSkillId;

    public byte TrainingTargetRank => this.Progression.TrainingTargetRank;

    public long TrainingFinishUtcMs => this.Progression.TrainingFinishUtcMs;

    public CharacterLook Look
    {
        get => _look;
        set => _look = value;
    }

    /// <summary>Gets the race, 1 until a look says otherwise.</summary>
    public ushort RaceId => this.Look.RaceId == 0 ? (ushort)1 : this.Look.RaceId;

    /// <summary>Forgets what was told.</summary>
    public void Reset()
    {
        this.Class = HeroArchetypeClass.Vanguard;
        this.Traits = CharacterTraits.None;
        _look = default;
        this.Progression.Clear();
    }

    /// <summary>Shows the flight a creative hero asked for before the server says so.</summary>
    public void SetCreativeFlightOptimistic(bool isFlying)
    {
        if (!this.IsCreative)
        {
            return;
        }

        this.Traits = isFlying
            ? (this.Traits | CharacterTraits.CreativeFlying)
            : (this.Traits & ~CharacterTraits.CreativeFlying);
    }

    /// <summary>Takes its share of the answer to an entry.</summary>
    public void Take(SelectCharacterReply enter)
    {
        this.Class = (HeroArchetypeClass)enter.ClassId;
        this.Traits = enter.Traits;
        _ = CharacterProgressionBinaryCodec.TryDeserializeInto(enter.ProgressionBlob.Span, this.Progression);
        if (enter.UnlockedSkillMask != 0UL)
        {
            this.Progression.SetUnlockedSkillMask(this.Progression.UnlockedSkillMask | (CharacterSkillMask)enter.UnlockedSkillMask);
        }

        _ = CharacterLook.TryCreate(enter.RaceId, enter.BodyType, enter.AppearanceOptions, out _look);
    }

    /// <summary>Takes the look of the hero's own spawn.</summary>
    public void Take(EntityEnteredViewEvent spawn) =>
        _ = CharacterLook.TryCreate(spawn.RaceId, spawn.BodyType, spawn.AppearanceOptions, out _look);

    /// <summary>Takes its share of the hero's numbers.</summary>
    public void Take(PlayerStatsChangedEvent stats)
    {
        this.Traits = stats.Traits;
        _ = CharacterProgressionBinaryCodec.TryDeserializeInto(stats.ProgressionBlob.Span, this.Progression);
        this.Progression.SetTraining(stats.TrainingSkillId, stats.TrainingTargetRank, stats.TrainingFinishAtUnixMs);
        this.Progression.SetUnlockedSkillMask(this.Progression.UnlockedSkillMask | stats.UnlockedSkillMask);
        ReadOnlySpan<ushort> equipped = stats.EquippedSkillIds.Span;
        int count = Math.Min(equipped.Length, CharacterProgressionState.MaxEquippedSkillSlots);
        for (int i = 0; i < count; i++)
        {
            if (this.Progression.GetEquippedSkill(i) != equipped[i])
            {
                this.Progression.SetEquippedSkill(i, equipped[i]);
            }
        }
    }
}
