// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Identity.S2C;
using Carbon.Desktop.Networking.Player;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class LocalPlayerStateTests
{
    [Fact]
    public void Reset_ClearsVitalsNeedsCooldownsAndWallet()
    {
        LocalPlayerState local = new();
        using PlayerStatsSync sync = new()
        {
            Power = 7_500UL,
            Potential = 420UL,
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
            CooldownSkillIds = new ushort[] { 1 },
            CooldownRemainingSeconds = new float[] { 4.5f },
        };
        _ = local.ApplyStatsSync(sync);

        using WalletSync wallet = new() { Sequence = 2, Gold = 500, Diamonds = 12 };
        local.ApplyWalletSync(wallet).Should().BeTrue();

        local.Reset();

        local.Power.Should().Be(100UL);
        local.Potential.Should().Be(0UL);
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

    [Theory]
    [InlineData(0f, 1.2f, 1.2f)]
    [InlineData(1.5f, 1.2f, 1.5f)]
    [InlineData(0.5f, 1.2f, 1.2f)]
    public void ApplyStatsSync_PotionWaitFromTheServer_ShowsTheLongerOfItAndTheClientsOwn(float own, float pushed, float shown)
    {
        LocalPlayerState local = new();
        if (own > 0f)
        {
            local.SkillCooldowns[ItemUseRules.PotionWaitId] = own;
        }

        using PlayerStatsSync sync = new()
        {
            CooldownSkillIds = new[] { AbilityInputEncoding.PotionCooldownId },
            CooldownRemainingSeconds = new[] { pushed },
        };

        _ = local.ApplyStatsSync(sync);

        local.SkillCooldowns[ItemUseRules.PotionWaitId].Should().Be(shown);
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
    public void ForgetWalletNumberAndNeeds_KeepsThePurseAndTakesTheNextMessage()
    {
        LocalPlayerState local = new();
        using WalletSync before = new() { Sequence = 9, Gold = 999, Diamonds = 3 };
        using WalletSync afresh = new() { Sequence = 1, Gold = 1_000, Diamonds = 3 };
        _ = local.ApplyWalletSync(before);

        local.ForgetWalletNumberAndNeeds();

        (local.Gold, local.Diamonds, local.HasWalletSync).Should().Be((999L, 3L, false));
        local.ApplyWalletSync(afresh).Should().BeTrue("the new link counts afresh");
        local.Gold.Should().Be(1_000);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyEnterWorld_EntryPushesInEitherOrder_KeepsWalletAndNeeds(bool pushesArriveFirst)
    {
        LocalPlayerState local = new();
        using WalletSync before = new() { Sequence = 9, Gold = 999 };
        using WalletSync wallet = new() { Sequence = 3, Gold = 321, Diamonds = 4 };
        using PlayerStatsSync needs = new() { Food = 25f, MaxFood = 100f, HungerState = 2 };
        using CharacterEnterWorld enter = new();
        _ = local.ApplyWalletSync(before);

        local.ResetWalletAndNeeds();
        if (pushesArriveFirst)
        {
            local.ApplyWalletSync(wallet).Should().BeTrue("the previous character's sequence was forgotten");
            _ = local.ApplyStatsSync(needs);
            local.ApplyEnterWorld(enter);
        }
        else
        {
            local.ApplyEnterWorld(enter);
            local.ApplyWalletSync(wallet).Should().BeTrue();
            _ = local.ApplyStatsSync(needs);
        }

        local.Gold.Should().Be(321);
        local.Food.Should().Be(25f);
        local.HungerState.Should().Be(2);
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
            Power = 5_000UL,
            Potential = 500UL,
            MaxHealth = 150f,
            MaxMana = 120f,
            MaxStamina = 110f,
            CooldownSkillIds = new ushort[] { AbilityInputEncoding.ActionLockCooldownId, TestSkillIds.ThunderstrikeId },
            CooldownRemainingSeconds = new float[] { 0.80f, 6.5f },
        };
        _ = local.ApplyStatsSync(sync);

        local.SkillActionLockRemaining.Should().BeApproximately(0.80f, 0.001f);
        local.SkillActionLockDuration.Should().BeApproximately(0.80f, 0.001f);
        local.SkillCooldowns.Should().NotContainKey(AbilityInputEncoding.ActionLockCooldownId);
        local.SkillCooldowns[TestSkillIds.ThunderstrikeId].Should().BeApproximately(6.5f, 0.001f);

        local.TickCooldowns(0.30f);
        local.SkillActionLockRemaining.Should().BeApproximately(0.50f, 0.001f);

        local.TickCooldowns(0.60f);
        local.SkillActionLockRemaining.Should().Be(0f);
        local.SkillActionLockDuration.Should().Be(0f);
    }
}
