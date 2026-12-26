// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Creatures.Pets;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

public sealed class PetRosterTests
{
    [Fact]
    public void TryRecoverDue_BringsBackEveryPetWhoseWaitIsOver_ChosenOrNot()
    {
        PetRoster roster = new();
        roster.TryAdd(new PetRecord(101, health: 0f, knockedOutUntilMs: 1_000L)).Should().BeTrue();
        roster.TryAdd(new PetRecord(103, health: 0f, knockedOutUntilMs: 2_000L)).Should().BeTrue();
        roster.TryAdd(new PetRecord(118, health: 0.5f)).Should().BeTrue();
        roster.TryChoose(2).Should().BeTrue();

        roster.TryRecoverDue(999L).Should().BeFalse();
        roster.TryRecoverDue(1_000L).Should().BeTrue();

        (roster[0].IsKnockedOut, roster[0].Health).Should().Be((false, 1f));
        roster[1].IsKnockedOut.Should().BeTrue();
        roster[2].Health.Should().Be(0.5f, "a hurt pet that was not knocked out does not heal here");
        roster.TryRecoverDue(1_000L).Should().BeFalse();
    }

    [Fact]
    public void Serialize_ThenDeserialize_KeepsPetsTheChoiceAndTheMisses()
    {
        PetRoster roster = new();
        roster.TryAdd(101).Should().BeTrue();
        roster.TryAdd(103).Should().BeTrue();
        roster.TryChoose(1).Should().BeTrue();
        roster.AddMiss(118);
        PetRules rules = CreatureContent.LoadDefault().Pets!;
        _ = roster[0].Grow(rules.ExperienceToNext(1) + 5U, rules);
        roster[0].TakeHit(0.75f * rules.MaxHealth(2) / rules.Settings.DamageTakenFraction, rules);
        _ = roster[0].Starve(rules.Settings.HungerMinutes * 60f * 0.6f, rules);
        roster[1].TakeHit(1_000_000f, rules);
        roster[1].TryKnockOut(1_800_000_000_000L, rules).Should().BeTrue();

        PetRoster read = PetRoster.Deserialize(roster.Serialize());

        read.Count.Should().Be(2);
        read.ActiveSlot.Should().Be(1);
        read.MissesOf(118).Should().Be(1);
        read.Active.Should().BeEquivalentTo(roster.Active);
        read[0].Should().BeEquivalentTo(roster[0]);
        read[0].Level.Should().Be(2);
        read[0].Experience.Should().Be(5U);
        read[0].Health.Should().BeApproximately(0.25f, 0.0001f);
        read[0].Fullness.Should().BeApproximately(40f, 0.001f);
        read[1].KnockedOutUntilMs.Should().Be(1_800_000_180_000L);
    }

    [Fact]
    public void Serialize_WithNothingToKeep_IsNull() => new PetRoster().Serialize().Should().BeNull();

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 9, 0, 1, 0 })]
    [InlineData(new byte[] { 1, 0, 6, 0 })]
    public void Deserialize_OfAnUnreadableBlob_IsEmpty(byte[] blob) => PetRoster.Deserialize(blob).Count.Should().Be(0);

    [Fact]
    public void TryAdd_PastSixPets_IsRefused()
    {
        PetRoster roster = new();
        for (int i = 0; i < PetRoster.Capacity; i++)
        {
            roster.TryAdd(101).Should().BeTrue();
        }

        roster.TryAdd(101).Should().BeFalse();
        roster.Count.Should().Be(6);
    }

    [Fact]
    public void TryRelease_OfAnEarlierSlot_KeepsTheSamePetChosen()
    {
        PetRoster roster = new();
        _ = roster.TryAdd(101);
        _ = roster.TryAdd(103);
        _ = roster.TryChoose(1);

        roster.TryRelease(0).Should().BeTrue();

        roster.Active!.Species.Should().Be(103);
    }
}
