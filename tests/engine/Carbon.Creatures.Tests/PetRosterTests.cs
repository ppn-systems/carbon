// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Creatures.Pets;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

public sealed class PetRosterTests
{
    [Fact]
    public void Serialize_ThenDeserialize_KeepsPetsTheChoiceAndTheMisses()
    {
        PetRoster roster = new();
        roster.TryAdd(101).Should().BeTrue();
        roster.TryAdd(103).Should().BeTrue();
        roster.TryChoose(1).Should().BeTrue();
        roster.AddMiss(118);
        roster[1].Level = 12;
        roster[1].Experience = 77U;
        roster[1].Fullness = 40f;
        roster[1].Health = 0.25f;
        roster[1].KnockedOutUntilMs = 1_800_000_180_000L;

        PetRoster read = PetRoster.Deserialize(roster.Serialize());

        read.Count.Should().Be(2);
        read.ActiveSlot.Should().Be(1);
        read.MissesOf(118).Should().Be(1);
        read.Active.Should().BeEquivalentTo(roster.Active);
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
