// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Pets;
using Carbon.Contracts.Entities.Pets.S2C;
using Carbon.Desktop.Abstractions.World.Pets;
using Carbon.Desktop.Networking.Pets;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client side of pets (ADR-104): the pushed stable.</summary>
public sealed class PetWindowTests
{
    [Fact]
    public void OnStatus_WithAKnockedOutPetAndAHint_BuildsTheView()
    {
        PetSession session = new(Outbox.Offline);

        using PetsChangedEvent status = new()
        {
            Result = PetResult.Tamed,
            Presence = PetPresence.Following,
            ActiveSlot = 1,
            HasHint = true,
            HintX = 10f,
            HintY = 20f,
            Pets = new PetWire[]
            {
                new() { Species = 101, Trait = (PetTrait)1, Level = 2, Experience = 0, ExperienceToNext = 80, Fullness = 100, Health = 0, KnockedOutMs = 60_000 },
                new() { Species = 103, Trait = (PetTrait)4, Level = 11, Experience = 5, ExperienceToNext = 440, Fullness = 40, Health = 90 },
            },
        };

        session.OnStatus(status);

        PetView view = session.View;
        view.Serial.Should().Be(1U);
        view.ActiveSlot.Should().Be(1);
        view.Hint.Should().Be(new Vector2(10f, 20f));
        view.Slots[0].KnockedOutUntil.Should().NotBeNull();
        view.Slots[1].Should().Match<PetSlotView>(p => p.Trait == PetTrait.Slow && p.Level == 11 && p.KnockedOutUntil == null);
        session.TrySend(PetAction.Summon, 0, 0).Should().BeFalse("there is no session to send on");
    }
}
