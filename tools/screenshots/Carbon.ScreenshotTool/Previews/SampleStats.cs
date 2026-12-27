// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Entities.Growth;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Progression.Characters;
using Carbon.Progression.Serialization;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>A sample push of the local player's stats, with or without six skills on the bar or Potential to spend.</summary>
internal static class SampleStats
{
    private static readonly float[] s_cooldownSeconds = [15f, 11f, 8f, 6f, 4f, 2f];
    private static readonly byte[] s_ranks = [5, 3, 1, 2, 1, 1];

    /// <summary>Six skills of different ranks on the bar, with what the sample says of the pools and of a training.</summary>
    public static void PushSkills(MultiplayerSession client, in SkillSample sample)
    {
        CharacterProgressionState progression = new();
        ushort[] slots = new ushort[s_ranks.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = (ushort)(i + 1);
            progression.SetSkillRank(slots[i], i == 0 ? sample.FirstRank : s_ranks[i]);
            progression.SetEquippedSkill(i, slots[i]);
        }

        using PlayerStatsChangedEvent stats = new()
        {
            Power = client.LocalPlayerPower,
            CurrentHealth = 100f,
            MaxHealth = 100f,
            CurrentMana = sample.Mana,
            MaxMana = 80f,
            CurrentStamina = sample.Stamina,
            MaxStamina = 100f,
            Potential = 1_250UL,
            UnlockedSkillMask = progression.UnlockedSkillMask,
            ProgressionBlob = CharacterProgressionBinaryCodec.Serialize(progression),
            EquippedSkillIds = slots,
            Cooldowns = sample.Cooldown > 0f
                ? new[] { new SkillCooldownWire { SkillId = slots[1], RemainingSeconds = sample.Cooldown } }
                : ReadOnlyMemory<SkillCooldownWire>.Empty,
            TrainingSkillId = sample.TrainingSkillId,
            TrainingTargetRank = sample.TrainingRank,
            TrainingFinishAtUnixMs = sample.TrainingFinishUtcMs,
        };
        client.Feature<LocalStatsSession>().OnPlayerStatsChangedEvent(stats);
    }

    public static void Push(MultiplayerSession client, float health, bool withSkills = false, bool cooling = false, ulong potential = 0UL)
    {
        CharacterProgressionState progression = new();
        if (potential > 0UL)
        {
            progression.SetAttribute(PrimaryAttributeId.MaxHealth, 3U);
            progression.SetAttribute(PrimaryAttributeId.Attack, 2U);
        }

        ushort[] slots = [];
        if (withSkills)
        {
            slots = new ushort[s_cooldownSeconds.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = (ushort)(i + 1);
                progression.SetSkillRank(slots[i], 1);
                progression.SetEquippedSkill(i, slots[i]);
            }
        }

        using PlayerStatsChangedEvent stats = new()
        {
            Power = client.LocalPlayerPower, // unchanged: a new figure would announce a breakthrough
            CurrentHealth = health,
            MaxHealth = 100f,
            CurrentMana = 80f,
            MaxMana = 80f,
            CurrentStamina = 100f,
            MaxStamina = 100f,
            Potential = potential,
            UnlockedSkillMask = progression.UnlockedSkillMask,
            ProgressionBlob = withSkills || potential > 0UL ? CharacterProgressionBinaryCodec.Serialize(progression) : ReadOnlyMemory<byte>.Empty,
            EquippedSkillIds = slots,
            Cooldowns = cooling
                ? s_cooldownSeconds.Select((seconds, i) => new SkillCooldownWire { SkillId = slots[i], RemainingSeconds = seconds }).ToArray()
                : ReadOnlyMemory<SkillCooldownWire>.Empty,
        };
        client.Feature<LocalStatsSession>().OnPlayerStatsChangedEvent(stats);
    }
}
