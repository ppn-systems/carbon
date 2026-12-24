// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Networking.Session;
using Carbon.Progression.Characters;
using Carbon.Progression.Serialization;

namespace Carbon.ScreenshotTool;

/// <summary>
/// <c>CARBON_UI_PREVIEW=loot-row|vitals-low|skills-cooldown|skill-cast</c>: sample state that play reaches only by luck
/// or hours, handed to the client's session as if the server had pushed it. Visual only: the server is told nothing,
/// except the one cast of <c>skill-cast</c>, which it refuses.
/// </summary>
/// <param name="session">The client session.</param>
/// <param name="preview">The preview name; any other than the four leaves this idle.</param>
internal sealed class SampleStatePreview(IWorldSession session, string? preview)
{
    public const string LootRow = "loot-row";
    public const string VitalsLow = "vitals-low";
    public const string SkillsCooldown = "skills-cooldown";
    public const string SkillCast = "skill-cast";

    private const int PushFrame = 10;
    private const int CastFrame = 40;

    // Frames between the cast and the shot: the effect is at its fullest (one frame is 1/15 s under CARBON_CAPTURE_FRAMES).
    private const int FramesAfterCast = 3;

    private const ushort CastSkillId = 2;
    private const float LootSpacing = 44f;
    private const ulong LootNetworkIdBase = 0xF000_0000_0000_0000UL;

    private static readonly float[] s_cooldownSeconds = [15f, 11f, 8f, 6f, 4f, 2f];

    private bool _pushed;
    private bool _cast;

    // One drop of each rarity, then a forged one, one reserved for another player and a pile of gold.
    private static readonly (ushort ItemId, byte Upgrade, LootCurrency Currency, int Count, bool Locked)[] s_loot =
    [
        (4, 0, LootCurrency.None, 12, false),
        (3, 0, LootCurrency.None, 1, false),
        (21, 0, LootCurrency.None, 1, false),
        (31, 0, LootCurrency.None, 1, false),
        (187, 0, LootCurrency.None, 1, false),
        (3, 7, LootCurrency.None, 1, false),
        (26, 0, LootCurrency.None, 1, true),
        (0, 0, LootCurrency.Gold, 250, false),
    ];

    /// <summary>Gets whether the shot must still wait for this preview.</summary>
    public bool IsCaptureWaiting(int frame) => preview switch
    {
        SkillCast => frame < CastFrame + FramesAfterCast,
        LootRow or VitalsLow or SkillsCooldown => frame < CastFrame,
        _ => false,
    };

    /// <summary>Gets what the preview failed to show, or <see langword="null"/>.</summary>
    public string? Failure =>
        preview is LootRow or VitalsLow or SkillsCooldown or SkillCast && !_pushed ? $"the '{preview}' sample was not shown"
        : preview == SkillCast && !_cast ? "the skill was not cast"
        : null;

    /// <summary>Hands the sample to the session before the frame updates.</summary>
    public void Update(int frame)
    {
        if (frame < PushFrame || session is not MultiplayerSession client)
        {
            return;
        }

        switch (preview)
        {
            case LootRow when !_pushed:
                this.PushLoot(client);
                break;
            case VitalsLow:
                this.PushStats(client, health: 22f);
                break;
            case SkillsCooldown:
                this.PushStats(client, health: 100f, withSkills: true, cooling: true);
                break;
            case SkillCast when !_cast:
                this.PushStats(client, health: 100f, withSkills: true);
                if (frame >= CastFrame)
                {
                    _cast = client.TryCastSkill(CastSkillId, client.LocalPlayerInterpolatedPosition + new Vector2(96f, 0f));
                }

                break;
            default:
                break;
        }
    }

    private void PushLoot(MultiplayerSession client)
    {
        Vector2 player = client.LocalPlayerInterpolatedPosition;
        float left = -(s_loot.Length - 1) * LootSpacing / 2f;
        for (int i = 0; i < s_loot.Length; i++)
        {
            (ushort itemId, byte upgrade, LootCurrency currency, int count, bool locked) = s_loot[i];
            using EntitySpawn spawn = new()
            {
                NetworkId = LootNetworkIdBase + (ulong)i,
                Kind = EntityKind.LootDrop,
                ArchetypeId = itemId,
                PositionX = player.X + left + (i * LootSpacing),
                PositionY = player.Y + 64f,
                Radius = 8f,
                CurrentHealth = 1f,
                MaxHealth = 1f,
                LootCount = count,
                WeaponUpgradeLevel = upgrade,
                LootCurrency = currency,
                LootOwnerNetworkId = locked ? LootNetworkIdBase : 0UL,
                LootProtectionMs = locked ? 600_000U : 0U,
            };
            client.OnEntitySpawn(spawn);
        }

        _pushed = true;
    }

    private void PushStats(MultiplayerSession client, float health, bool withSkills = false, bool cooling = false)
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
            Power = 100UL,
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
        client.OnPlayerStatsSync(stats);
        _pushed = true;
    }
}
