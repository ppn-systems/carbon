// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Desktop.Abstractions.World;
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
        LocalPlayerState local = new(new Lock());
        using PlayerStatsChangedEvent sync = new()
        {
            Power = 7_500UL,
            Potential = 420UL,
            CurrentHealth = 55f,
            MaxHealth = 200f,
            CurrentMana = 30f,
            MaxMana = 120f,
            MaxStamina = 140f,
            Food = 25f,
            MaxFood = 100f,
            HungerState = 2,
            Rest = 40f,
            MaxRest = 100f,
            RestState = 1,
            RestMode = RestMode.Sitting,
            Cooldowns = new SkillCooldownWire[] { new() { SkillId = 1, RemainingSeconds = 4.5f } },
        };
        _ = local.ApplyStatsSync(sync);

        using WalletChangedEvent wallet = new() { Sequence = 2, Gold = 500, Diamonds = 12 };
        local.Purse.Take(wallet).Should().BeTrue();

        local.Reset();

        local.Vitals.Power.Should().Be(100UL);
        local.Vitals.Potential.Should().Be(0UL);
        local.Vitals.Health.Should().Be(100f);
        local.Vitals.MaxHealth.Should().Be(100f);
        local.Vitals.Mana.Should().Be(80f);
        local.Vitals.MaxMana.Should().Be(80f);
        local.Vitals.MaxStamina.Should().Be(100f);
        local.Purse.Gold.Should().Be(0);
        local.Purse.Diamonds.Should().Be(0);
        local.Needs.Food.Should().Be(100f);
        local.Needs.HungerState.Should().Be(0);
        local.Needs.RestMode.Should().Be(RestMode.None);
        local.Waits.Cooldowns.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0f, 1.2f, 1.2f)]
    [InlineData(1.5f, 1.2f, 1.5f)]
    [InlineData(0.5f, 1.2f, 1.2f)]
    public void ApplyStatsSync_PotionWaitFromTheServer_ShowsTheLongerOfItAndTheClientsOwn(float own, float pushed, float shown)
    {
        LocalPlayerState local = new(new Lock());
        if (own > 0f)
        {
            local.Waits.Cooldowns[ItemUseRules.PotionWaitId] = own;
        }

        using PlayerStatsChangedEvent sync = new()
        {
            Cooldowns = new SkillCooldownWire[] { new() { SkillId = AbilityInputEncoding.PotionCooldownId, RemainingSeconds = pushed } },
        };

        _ = local.ApplyStatsSync(sync);

        local.Waits.Cooldowns[ItemUseRules.PotionWaitId].Should().Be(shown);
    }

    [Fact]
    public void ApplyWalletSync_IgnoresOutOfOrderPackets()
    {
        LocalPlayerState local = new(new Lock());
        using WalletChangedEvent newer = new() { Sequence = 5, Gold = 300, Diamonds = 8 };
        using WalletChangedEvent stale = new() { Sequence = 4, Gold = 100, Diamonds = 1 };

        local.Purse.Take(newer).Should().BeTrue();
        local.Purse.Take(stale).Should().BeFalse();
        local.Purse.Gold.Should().Be(300);
        local.Purse.Diamonds.Should().Be(8);
    }

    [Fact]
    public void ForgetWalletNumberAndNeeds_KeepsThePurseAndTakesTheNextMessage()
    {
        LocalPlayerState local = new(new Lock());
        using WalletChangedEvent before = new() { Sequence = 9, Gold = 999, Diamonds = 3 };
        using WalletChangedEvent afresh = new() { Sequence = 1, Gold = 1_000, Diamonds = 3 };
        _ = local.Purse.Take(before);

        local.Purse.ForgetNumber();
        local.Needs.Reset();

        (local.Purse.Gold, local.Purse.Diamonds, local.Purse.HasWalletSync).Should().Be((999L, 3L, false));
        local.Purse.Take(afresh).Should().BeTrue("the new link counts afresh");
        local.Purse.Gold.Should().Be(1_000);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyEnterWorld_EntryPushesInEitherOrder_KeepsWalletAndNeeds(bool pushesArriveFirst)
    {
        LocalPlayerState local = new(new Lock());
        using WalletChangedEvent before = new() { Sequence = 9, Gold = 999 };
        using WalletChangedEvent wallet = new() { Sequence = 3, Gold = 321, Diamonds = 4 };
        using PlayerStatsChangedEvent needs = new() { Food = 25f, MaxFood = 100f, HungerState = 2 };
        using SelectCharacterReply enter = new();
        _ = local.Purse.Take(before);

        local.Purse.Empty();
        local.Needs.Reset();
        if (pushesArriveFirst)
        {
            local.Purse.Take(wallet).Should().BeTrue("the previous character's sequence was forgotten");
            _ = local.ApplyStatsSync(needs);
            local.ApplyEnterWorld(enter);
        }
        else
        {
            local.ApplyEnterWorld(enter);
            local.Purse.Take(wallet).Should().BeTrue();
            _ = local.ApplyStatsSync(needs);
        }

        local.Purse.Gold.Should().Be(321);
        local.Needs.Food.Should().Be(25f);
        local.Needs.HungerState.Should().Be(2);
    }

    [Fact]
    public void TickCooldowns_DecrementsAndRemovesExpiredSkills()
    {
        LocalPlayerState local = new(new Lock());
        local.Waits.Cooldowns[1] = 1.5f;
        local.Waits.Cooldowns[2] = 0.25f;

        local.Waits.Tick(0.5f);

        local.Waits.Cooldowns.Should().ContainKey(1).WhoseValue.Should().BeApproximately(1.0f, 0.001f);
        local.Waits.Cooldowns.Should().NotContainKey(2);
    }

    [Fact]
    public void ApplyStatsSync_ExtractsSharedActionLockSeparateFromSkillCooldownsAndDecaysIt()
    {
        LocalPlayerState local = new(new Lock());
        using PlayerStatsChangedEvent sync = new()
        {
            Power = 5_000UL,
            Potential = 500UL,
            MaxHealth = 150f,
            MaxMana = 120f,
            MaxStamina = 110f,
            Cooldowns = new SkillCooldownWire[]
            {
                new() { SkillId = AbilityInputEncoding.ActionLockCooldownId, RemainingSeconds = 0.80f },
                new() { SkillId = TestSkillIds.ThunderstrikeId, RemainingSeconds = 6.5f },
            },
        };
        _ = local.ApplyStatsSync(sync);

        local.Waits.LockRemaining.Should().BeApproximately(0.80f, 0.001f);
        local.Waits.LockDuration.Should().BeApproximately(0.80f, 0.001f);
        local.Waits.Cooldowns.Should().NotContainKey(AbilityInputEncoding.ActionLockCooldownId);
        local.Waits.Cooldowns[TestSkillIds.ThunderstrikeId].Should().BeApproximately(6.5f, 0.001f);

        local.Waits.Tick(0.30f);
        local.Waits.LockRemaining.Should().BeApproximately(0.50f, 0.001f);

        local.Waits.Tick(0.60f);
        local.Waits.LockRemaining.Should().Be(0f);
        local.Waits.LockDuration.Should().Be(0f);
    }
}
