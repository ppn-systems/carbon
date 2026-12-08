// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Networking.Player;
using FluentAssertions;
using Xunit;
using Carbon.Items.Progression.Skills;

namespace Carbon.Desktop.Tests;

public sealed class LocalPlayerStateTests
{
    [Fact]
    public void Reset_ClearsVitalsNeedsCooldownsAndWallet()
    {
        LocalPlayerState local = new();
        using PlayerStatsSync sync = new()
        {
            Level = 7,
            Experience = 420,
            XpToNextLevel = 1000,
            CurrentHealth = 55f,
            MaxHealth = 200f,
            CurrentMana = 30f,
            MaxMana = 120f,
            MaxStamina = 140f,
            Defense = 9f,
            Food = 25f,
            MaxFood = 100f,
            HungerState = 2,
            Rest = 40f,
            MaxRest = 100f,
            RestState = 1,
            RestMode = RestMode.Sitting,
            UnspentStatPoints = 3,
            UnspentSkillPoints = 2,
            CooldownSkillIds = new ushort[] { 1 },
            CooldownRemainingSeconds = new float[] { 4.5f },
        };
        _ = local.ApplyStatsSync(sync);

        using WalletSync wallet = new() { Sequence = 2, Gold = 500, Diamonds = 12 };
        local.ApplyWalletSync(wallet).Should().BeTrue();

        local.Reset();

        local.Level.Should().Be(1);
        local.Health.Should().Be(100f);
        local.MaxHealth.Should().Be(100f);
        local.Mana.Should().Be(80f);
        local.MaxMana.Should().Be(80f);
        local.MaxStamina.Should().Be(100f);
        local.Gold.Should().Be(0);
        local.Diamonds.Should().Be(0);
        local.Food.Should().Be(100f);
        local.HungerState.Should().Be(0);
        local.RestMode.Should().Be(RestMode.None);
        local.SkillCooldowns.Should().BeEmpty();
    }

    [Fact]
    public void ApplyWalletSync_IgnoresOutOfOrderPackets()
    {
        LocalPlayerState local = new();
        using WalletSync newer = new() { Sequence = 5, Gold = 300, Diamonds = 8 };
        using WalletSync stale = new() { Sequence = 4, Gold = 100, Diamonds = 1 };

        local.ApplyWalletSync(newer).Should().BeTrue();
        local.ApplyWalletSync(stale).Should().BeFalse();
        local.Gold.Should().Be(300);
        local.Diamonds.Should().Be(8);
    }

    [Fact]
    public void TickCooldowns_DecrementsAndRemovesExpiredSkills()
    {
        LocalPlayerState local = new();
        local.SkillCooldowns[1] = 1.5f;
        local.SkillCooldowns[2] = 0.25f;

        local.TickCooldowns(0.5f);

        local.SkillCooldowns.Should().ContainKey(1).WhoseValue.Should().BeApproximately(1.0f, 0.001f);
        local.SkillCooldowns.Should().NotContainKey(2);
    }

    [Fact]
    public void ApplyStatsSync_ExtractsSharedActionLockSeparateFromSkillCooldownsAndDecaysIt()
    {
        LocalPlayerState local = new();
        using PlayerStatsSync sync = new()
        {
            Level = 5,
            XpToNextLevel = 500,
            MaxHealth = 150f,
            MaxMana = 120f,
            MaxStamina = 110f,
            CooldownSkillIds = new ushort[] { AbilityInputEncoding.ActionLockCooldownId, SkillCatalog.ThunderstrikeId },
            CooldownRemainingSeconds = new float[] { 0.80f, 6.5f },
        };
        _ = local.ApplyStatsSync(sync);

        local.SkillActionLockRemaining.Should().BeApproximately(0.80f, 0.001f);
        local.SkillActionLockDuration.Should().BeApproximately(0.80f, 0.001f);
        local.SkillCooldowns.Should().NotContainKey(AbilityInputEncoding.ActionLockCooldownId);
        local.SkillCooldowns[SkillCatalog.ThunderstrikeId].Should().BeApproximately(6.5f, 0.001f);

        local.TickCooldowns(0.30f);
        local.SkillActionLockRemaining.Should().BeApproximately(0.50f, 0.001f);

        local.TickCooldowns(0.60f);
        local.SkillActionLockRemaining.Should().Be(0f);
        local.SkillActionLockDuration.Should().Be(0f);
    }
}
