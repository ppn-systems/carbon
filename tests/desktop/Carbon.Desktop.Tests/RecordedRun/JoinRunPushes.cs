// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>What the server pushes around a way in: the wallet, the hero's numbers with a skill's wait, another figure and a blow on it.</summary>
internal static class JoinRunPushes
{
    public const ulong Own = 9UL;
    public const ulong Other = 700UL;

    private static ulong s_walletNumber = 100UL;

    public static void Fill(JoinRunFeatures features) => Send(features, Other, 500L, 61f, 12f, 61f);

    /// <summary>What comes between the request and its answer.</summary>
    public static void Before(JoinRunFeatures features) => Send(features, 701UL, 321L, 42f, 9f, 42f);

    /// <summary>What comes after the answer.</summary>
    public static void After(JoinRunFeatures features) => Send(features, 702UL, 654L, 77f, 5f, 77f);

    private static void Send(JoinRunFeatures features, ulong figure, long gold, float food, float wait, float health)
    {
        using WalletChangedEvent wallet = new() { Sequence = ++s_walletNumber, Gold = gold, Diamonds = 3L };
        features.Take(wallet);
        using PlayerStatsChangedEvent stats = new()
        {
            CurrentHealth = health,
            MaxHealth = 100f,
            Power = 900UL,
            MaxMana = 80f,
            MaxStamina = 100f,
            Food = food,
            MaxFood = 100f,
            Rest = food,
            MaxRest = 100f,
            Cooldowns = new SkillCooldownWire[] { new() { SkillId = 7, RemainingSeconds = wait } },
        };
        features.Take(stats);
        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = figure,
            Kind = EntityKind.Player,
            Name = "other",
            PositionX = 30f,
            PositionY = 10f,
            Radius = 7f,
            CurrentHealth = 50f,
            MaxHealth = 50f,
        };
        features.Take(spawn);
        using CombatHitEvent blow = new() { AttackerNetworkId = Own, DefenderNetworkId = figure, Damage = 8f, RemainingHealth = 42f };
        features.Take(blow);
    }
}
