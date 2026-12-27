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
            Species = new ushort[] { 101, 103 },
            Traits = "\u0001\u0004"u8.ToArray(),
            Levels = "\u0002\u000b"u8.ToArray(),
            Experience = new uint[] { 0, 5 },
            ExperienceToNext = new uint[] { 80, 440 },
            Fullness = "d("u8.ToArray(),
            Health = "\0Z"u8.ToArray(),
            KnockedOutMs = new uint[] { 60_000, 0 },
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
