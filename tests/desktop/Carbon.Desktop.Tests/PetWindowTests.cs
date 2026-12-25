// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Pets;
using Carbon.Desktop.Hud.Pets;
using Carbon.Desktop.Networking.Pets;
using Carbon.Testing;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client side of pets (ADR-104): the pushed stable and what the window's buttons send.</summary>
public sealed class PetWindowTests
{
    private const int Width = 1280;
    private const int Height = 720;

    [Fact]
    public void OnStatus_WithAKnockedOutPetAndAHint_BuildsTheView()
    {
        PetSession session = new(Outbox.Offline);

        using PetStatus status = new()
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

        PetView view = session.Current;
        view.Serial.Should().Be(1U);
        view.ActiveSlot.Should().Be(1);
        view.Hint.Should().Be(new Vector2(10f, 20f));
        view.Slots[0].KnockedOutUntil.Should().NotBeNull();
        view.Slots[1].Should().Match<PetSlotView>(p => p.Trait == PetTrait.Slow && p.Level == 11 && p.KnockedOutUntil == null);
        session.TrySend(PetAction.Summon, 0, 0).Should().BeFalse("there is no session to send on");
    }

    [Fact]
    public void HandleClick_OnTheButtons_SendsSummonDismissAndReleaseOnlyAfterASecondPress()
    {
        IWorldReadModel world = Substitute.For<IWorldReadModel>();
        PetSlotView pet = new(101, PetTrait.Fetch, 1, 0U, 40U, 100, 100, null);
        world.Pets.Returns(new PetView(1U, PetResult.None, PetPresence.Following, 0, 7UL, null, [pet, pet]));
        IGameplayController controller = Substitute.For<IGameplayController>();
        ManualClock clock = new();
        PetWindowWidget window = new(clock);
        window.OnOpened(world);

        Click(window, world, controller, PetWindowLayout.Button(Width, Height, 0));
        controller.Received(1).TrySendPetCommand(PetAction.Dismiss, 0, 0);

        Click(window, world, controller, PetWindowLayout.Row(Width, Height, 1));
        Click(window, world, controller, PetWindowLayout.Button(Width, Height, 0));
        controller.Received(1).TrySendPetCommand(PetAction.Summon, 1, 0);

        Click(window, world, controller, PetWindowLayout.Button(Width, Height, 2));
        controller.DidNotReceive().TrySendPetCommand(PetAction.Release, Arg.Any<byte>(), Arg.Any<byte>());
        Click(window, world, controller, PetWindowLayout.Button(Width, Height, 2));
        controller.DidNotReceive().TrySendPetCommand(PetAction.Release, Arg.Any<byte>(), Arg.Any<byte>());
        clock.Advance(TimeSpan.FromSeconds(1.0));
        Click(window, world, controller, PetWindowLayout.Button(Width, Height, 2));
        controller.Received(1).TrySendPetCommand(PetAction.Release, 1, 0);

        window.HandleClick(Vector2.Zero, world, controller, Width, Height).Should().BeFalse("a click outside closes the window");
    }

    private static void Click(PetWindowWidget window, IWorldReadModel world, IGameplayController controller, Graphics.Batching.Common.RectangleF rect) =>
        window.HandleClick(new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f)), world, controller, Width, Height)
            .Should().BeTrue();
}
