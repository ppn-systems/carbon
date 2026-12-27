// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Pets;
using Carbon.Creatures.Pets;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Every pet of the stable gets well by itself, chosen or not (ADR-104).</summary>
public sealed class PetRecoveryWorldTests
{
    private const ulong Conn = PetWorldFixture.Conn;

    [Theory]
    [InlineData("dismissed")]
    [InlineData("changed")]
    [InlineData("dismissed, signed out and in")]
    public void KnockedOutPet_NotChosen_IsWholeAfterItsWait(string what)
    {
        PetWorldFixture f = new();
        PetRecord pet = f.GivePet();
        KnockOut(f, pet);
        if (what == "changed")
        {
            _ = f.GivePet(species: 103);
        }
        else
        {
            f.World.TryPetCommand(Conn, PetAction.Dismiss, 0, 0).Should().Be(OpStatus.Ok);
        }

        f.Step(1);
        if (what == "dismissed, signed out and in")
        {
            _ = f.Relog();
            pet = f.Hero.Pets[0];
        }

        f.Time.Now += TimeSpan.FromSeconds(179);
        f.Step(2);
        pet.IsKnockedOut.Should().BeTrue();
        Recoveries(f).Should().Be(0);

        f.Time.Now += TimeSpan.FromSeconds(2);
        f.Step(3);

        pet.IsKnockedOut.Should().BeFalse();
        pet.Health.Should().Be(1f);
        Recoveries(f).Should().Be(1);
        f.LastStatus.Slots[0].KnockedOutMs.Should().Be(0U);
    }

    [Fact]
    public void KnockedOutPets_DueOnTheSameTick_AreToldOnce()
    {
        PetWorldFixture f = new();
        PetRecord first = f.GivePet();
        KnockOut(f, first);
        PetRecord second = f.GivePet(species: 103);
        KnockOut(f, second);
        f.World.TryPetCommand(Conn, PetAction.Dismiss, 0, 0).Should().Be(OpStatus.Ok);
        f.Step(1);

        f.Time.Now += TimeSpan.FromSeconds(181);
        f.Step(3);

        (first.IsKnockedOut || second.IsKnockedOut).Should().BeFalse();
        Recoveries(f).Should().Be(1);
    }

    private static void KnockOut(PetWorldFixture f, PetRecord pet) =>
        WorldProbe.SetPet(pet, health: 0f, knockedOutUntilMs: f.Time.GetUtcNow().ToUnixTimeMilliseconds() + 180_000L);

    private static int Recoveries(PetWorldFixture f) =>
        f.Sink.PetStatuses.Count(s => s.Status.Result == PetResult.Recovered);
}
