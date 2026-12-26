// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Progression.Characters;
using Carbon.Progression.Serialization;

namespace Carbon.ScreenshotTool;

/// <summary>
/// <c>CARBON_UI_PREVIEW=loot-row|vitals-low|skills-cooldown|skill-cast|boss-omen|boss-phase</c>: sample state that play reaches only by luck
/// or hours, handed to the client's session as if the server had pushed it. Visual only: the server is told nothing,
/// except the one cast of <c>skill-cast</c>, which it refuses.
/// </summary>
/// <param name="session">The client session.</param>
/// <param name="preview">The preview name; any other than the six leaves this idle.</param>
internal sealed class SampleStatePreview(IWorldSession session, string? preview)
{
    public const string LootRow = "loot-row";
    public const string VitalsLow = "vitals-low";
    public const string SkillsCooldown = "skills-cooldown";
    public const string SkillCast = "skill-cast";
    public const string BossOmen = "boss-omen";
    public const string BossPhase = "boss-phase";
    public const string SheetPotential = "sheet-potential";

    // Enough for the cheap attributes and not the dear ones, so the sheet shows both prices.
    private const ulong SamplePotential = 1_250UL;

    // The phase's sample: a Glacial Titan beside the hero that drops from full health to two fifths just before the shot.
    private const ushort PhaseSpecies = 116;
    private const ulong PhaseNetworkId = 0xF100_0000_0000_0000UL;
    private Vector2? _phasePlace;

    // The omen's sample: a Tempest Roc due up and right of the hero in CARBON_OMEN_SECONDS, counting down from the shot.
    private const ushort OmenSpecies = 128;
    private const float OmenEast = 130f;
    private const float OmenNorth = 70f;
    private const int ShotFrame = 90;
    private readonly float _omenSeconds =
        float.TryParse(Environment.GetEnvironmentVariable("CARBON_OMEN_SECONDS"), CultureInfo.InvariantCulture, out float seconds) ? seconds : 40f;
    private Vector2? _omenPlace;

    private const int PushFrame = 10;
    private const int CastFrame = 40;

    // Frames between the cast and the shot: the effect is at its fullest (one frame is 1/15 s under CARBON_CAPTURE_FRAMES).
    private const int FramesAfterCast = 3;

    private const ushort CastSkillId = 2;
    // The drops stand on a ring round the hero: a drop shows its name only within 175 px of the player, and at this
    // radius neighbouring names do not cover each other.
    private const float LootRadius = 80f;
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
        LootRow or VitalsLow or SkillsCooldown or SheetPotential => frame < CastFrame,
        BossOmen or BossPhase => frame < ShotFrame,
        _ => false,
    };

    /// <summary>Gets what the preview failed to show, or <see langword="null"/>.</summary>
    public string? Failure =>
        preview is LootRow or VitalsLow or SkillsCooldown or SkillCast or BossOmen or BossPhase or SheetPotential && !_pushed ? $"the '{preview}' sample was not shown"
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
            case BossOmen:
                this.PushOmen(client, frame);
                break;
            case BossPhase when frame is >= ShotFrame - 30 and <= ShotFrame:
                this.PushBoss(client, frame < ShotFrame ? 1f : 0.4f);
                break;
            case SheetPotential:
                this.PushStats(client, health: 100f, potential: SamplePotential);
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

    private void PushOmen(MultiplayerSession client, int frame)
    {
        if (frame < ShotFrame - 30)
        {
            return;
        }

        _omenPlace ??= client.LocalPlayerInterpolatedPosition + new Vector2(OmenEast, -OmenNorth);
        float left = _omenSeconds - (MathF.Max(0f, frame - ShotFrame) / 15f);
        using WorldBossStatus status = new()
        {
            Phase = left > 0f ? WorldBossPhase.Announced : WorldBossPhase.Active,
            Species = OmenSpecies,
            X = _omenPlace.Value.X,
            Y = _omenPlace.Value.Y,
            TimeLeftMs = (uint)(MathF.Max(0f, left) * 1000f),
        };
        client.Feature<Carbon.Desktop.Networking.Bosses.WorldBossSession>().OnStatus(status);
        _pushed = true;
    }

    private void PushBoss(MultiplayerSession client, float share)
    {
        _phasePlace ??= client.LocalPlayerInterpolatedPosition + new Vector2(96f, -48f);
        using EntitySpawn boss = new()
        {
            NetworkId = PhaseNetworkId,
            Kind = EntityKind.Monster,
            ArchetypeId = PhaseSpecies,
            MonsterRank = (byte)Carbon.Contracts.Entities.MonsterRank.Boss,
            PositionX = _phasePlace.Value.X,
            PositionY = _phasePlace.Value.Y,
            Radius = 16f,
            CurrentHealth = 1000f * share,
            MaxHealth = 1000f,
        };
        client.Feature<RemoteEntitySession>().OnEntitySpawn(boss);
        _pushed = true;
    }

    private void PushLoot(MultiplayerSession client)
    {
        Vector2 player = client.LocalPlayerInterpolatedPosition;
        for (int i = 0; i < s_loot.Length; i++)
        {
            (ushort itemId, byte upgrade, LootCurrency currency, int count, bool locked) = s_loot[i];
            (float sin, float cos) = MathF.SinCos((-MathF.PI * 7f / 8f) + (i * MathF.Tau / s_loot.Length));
            using EntitySpawn spawn = new()
            {
                NetworkId = LootNetworkIdBase + (ulong)i,
                Kind = EntityKind.LootDrop,
                ArchetypeId = itemId,
                PositionX = player.X + (cos * LootRadius),
                PositionY = player.Y + (sin * LootRadius),
                Radius = 8f,
                CurrentHealth = 1f,
                MaxHealth = 1f,
                LootCount = count,
                WeaponUpgradeLevel = upgrade,
                LootCurrency = currency,
                LootOwnerNetworkId = locked ? LootNetworkIdBase : 0UL,
                LootProtectionMs = locked ? 600_000U : 0U,
            };
            client.Feature<RemoteEntitySession>().OnEntitySpawn(spawn);
        }

        _pushed = true;
    }

    private void PushStats(MultiplayerSession client, float health, bool withSkills = false, bool cooling = false, ulong potential = 0UL)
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
            Potential = potential,
            UnlockedSkillMask = progression.UnlockedSkillMask,
            ProgressionBlob = withSkills || potential > 0UL ? CharacterProgressionBinaryCodec.Serialize(progression) : ReadOnlyMemory<byte>.Empty,
            EquippedSkillIds = slots,
            CooldownSkillIds = cooling ? slots : ReadOnlyMemory<ushort>.Empty,
            CooldownRemainingSeconds = cooling ? s_cooldownSeconds : ReadOnlyMemory<float>.Empty,
        };
        client.Feature<LocalStatsSession>().OnPlayerStatsSync(stats);
        _pushed = true;
    }
}
