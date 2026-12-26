// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Progression.Characters;
using Carbon.Progression.Serialization;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>A sample push of the local player's stats, with or without six skills on the bar.</summary>
internal static class SampleStats
{
    private static readonly float[] s_cooldownSeconds = [15f, 11f, 8f, 6f, 4f, 2f];

    public static void Push(MultiplayerSession client, float health, bool withSkills = false, bool cooling = false)
    {
        CharacterProgressionState progression = new();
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

        using PlayerStatsSync stats = new()
        {
            Power = client.LocalPlayerPower, // unchanged: a new figure would announce a breakthrough
            CurrentHealth = health,
            MaxHealth = 100f,
            CurrentMana = 80f,
            MaxMana = 80f,
            CurrentStamina = 100f,
            MaxStamina = 100f,
            Defense = 2f,
            UnlockedSkillMask = progression.UnlockedSkillMask,
            ProgressionBlob = withSkills ? CharacterProgressionBinaryCodec.Serialize(progression) : ReadOnlyMemory<byte>.Empty,
            EquippedSkillIds = slots,
            CooldownSkillIds = cooling ? slots : ReadOnlyMemory<ushort>.Empty,
            CooldownRemainingSeconds = cooling ? s_cooldownSeconds : ReadOnlyMemory<float>.Empty,
        };
        client.Feature<LocalStatsSession>().OnPlayerStatsSync(stats);
    }
}
