// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Pets;
using Carbon.Creatures.Pets;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

/// <summary>What changes one pet: hunger, hits, being knocked out, rest, growth and its owner (ADR-104 D4 to D6).</summary>
public sealed class PetRecordTests
{
    private const long Now = 1_800_000_000_000L;

    private static readonly PetRules s_rules = CreatureContent.LoadDefault().Pets!;

    // The seconds in which a full pet loses one point of fullness.
    private static float SecondsPerPoint => s_rules.Settings.HungerMinutes * 60f / PetRecord.MaxFullness;

    [Fact]
    public void Starve_TellsOnlyWhenAnotherTenthIsGone()
    {
        PetRecord pet = new(101);

        pet.Starve(5f * SecondsPerPoint, s_rules).Should().BeFalse("95 is still in the top tenth");
        pet.Starve(6f * SecondsPerPoint, s_rules).Should().BeTrue("89 is in the next one");

        pet.Fullness.Should().BeApproximately(89f, 0.001f);
    }

    [Fact]
    public void Starve_StopsAtNothing()
    {
        PetRecord pet = new(101, fullness: 1f);

        pet.Starve(5f * SecondsPerPoint, s_rules).Should().BeTrue();

        pet.Fullness.Should().Be(0f);
        pet.IsStarving.Should().BeTrue();
        pet.Starve(SecondsPerPoint, s_rules).Should().BeFalse();
    }

    [Theory]
    [InlineData(99f, true)]
    [InlineData(99.5f, false)]
    public void IsHungry_UpToNinetyNine(float fullness, bool hungry) => new PetRecord(101, fullness: fullness).IsHungry.Should().Be(hungry);

    [Fact]
    public void Eat_FillsByOneItemAndNeverPastFull()
    {
        PetRecord pet = new(101, fullness: 10f);

        pet.Eat(s_rules);
        pet.Fullness.Should().Be(10f + s_rules.Settings.FoodFullness);

        pet.Eat(s_rules);
        pet.Eat(s_rules);
        pet.Fullness.Should().Be(PetRecord.MaxFullness);
    }

    [Fact]
    public void TakeHit_CostsItsShareOfItsOwnHealth()
    {
        PetRecord pet = new(101, level: 3);

        pet.TakeHit(10f, s_rules);

        pet.Health.Should().BeApproximately(1f - (10f * s_rules.Settings.DamageTakenFraction / s_rules.MaxHealth(3)), 0.0001f);
        pet.TryKnockOut(Now, s_rules).Should().BeFalse("it still stands");
        pet.IsKnockedOut.Should().BeFalse();
    }

    [Fact]
    public void KnockedOutPet_ReturnsWholeWhenTheWaitIsOver()
    {
        PetRecord pet = new(101);
        long wait = (long)(s_rules.Settings.KnockedOutSeconds * 1000f);
        pet.TakeHit(1_000_000f, s_rules);

        pet.TryKnockOut(Now, s_rules).Should().BeTrue();

        pet.TryRecover(Now + wait - 1L).Should().BeFalse();
        pet.IsKnockedOut.Should().BeTrue();
        pet.TryRecover(Now + wait).Should().BeTrue();
        pet.IsKnockedOut.Should().BeFalse();
        pet.Health.Should().Be(1f);
        pet.TryRecover(Now + wait).Should().BeFalse("it is back already");
    }

    [Fact]
    public void TryHealOneSecond_GivesASixtiethUpToWhole()
    {
        PetRecord pet = new(101, health: 0.5f);

        pet.TryHealOneSecond().Should().BeTrue();
        pet.Health.Should().BeApproximately(0.5f + (1f / 60f), 0.0001f);

        PetRecord almost = new(101, health: 0.999f);
        almost.TryHealOneSecond().Should().BeTrue();
        almost.Health.Should().Be(1f);
        almost.TryHealOneSecond().Should().BeFalse();
    }

    [Fact]
    public void Grow_CarriesTheRestOverSeveralLevels()
    {
        PetRecord pet = new(101);

        int gained = pet.Grow(s_rules.ExperienceToNext(1) + s_rules.ExperienceToNext(2) + 3U, s_rules);

        gained.Should().Be(2);
        pet.Level.Should().Be(3);
        pet.Experience.Should().Be(3U);
    }

    [Fact]
    public void Grow_AtTheTopLevelKeepsNothing()
    {
        PetRecord pet = new(101, level: (byte)s_rules.Settings.MaxLevel);

        pet.Grow(10_000U, s_rules).Should().Be(0);

        pet.Experience.Should().Be(0U);
    }

    [Theory]
    [InlineData("free", PetPresence.Following)]
    [InlineData("dead", PetPresence.Hidden)]
    [InlineData("bout", PetPresence.Hidden)]
    [InlineData("arena", PetPresence.Hidden)]
    [InlineData("swimming", PetPresence.Hidden)]
    [InlineData("aboard", PetPresence.Hidden)]
    [InlineData("riding", PetPresence.Hidden)]
    public void PresenceWith_FollowsWhatTheOwnerDoes(string doing, PetPresence expected)
    {
        PetOwner owner = new(
            IsDead: doing == "dead",
            IsInBout: doing == "bout",
            IsInArena: doing == "arena",
            IsSwimming: doing == "swimming",
            IsAboard: doing == "aboard",
            IsRiding: doing == "riding");

        new PetRecord(101).PresenceWith(in owner).Should().Be(expected);
        new PetRecord(101, knockedOutUntilMs: Now).PresenceWith(in owner).Should().Be(PetPresence.KnockedOut);
    }
}
