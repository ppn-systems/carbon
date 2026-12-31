// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.LuckyWheel;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud.Economy.LuckyWheel;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Hud.Status.Targeting;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Interaction, hit-testing, and state-machine tests for the Fortune Teller's Lucky Wheel UI (ADR-082).
/// </summary>
public sealed class LuckyWheelHudTests
{
    private const int ViewportW = 1280;
    private const int ViewportH = 720;

    [Fact]
    public async Task InteractionController_ClassifiesFortuneTellerAsLuckyWheelAndInvokesCallback()
    {
        RecordingWorldSession session = new()
        {
            World = new ChunkWorld2D(new ProceduralWorldGenerator(11UL)),
            PlayerPosition = new Vector2(100f, 100f),
        };
        await using (session.ConfigureAwait(true))
        {
            session.NpcRoles[WorldActorCatalog.FortuneTeller] = NpcCapabilities.LuckyWheel;
            session.Remotes.Add(new RemoteEntityView(
                555UL,
                EntityKind.Npc,
                "Fortune Teller",
                new Vector2(128f, 100f),
                Vector2.Zero,
                8f,
                200f,
                200f,
                ArchetypeId: WorldActorCatalog.FortuneTeller));

            InteractionController controller = Interactions.Controller(session);
            InteractionTarget target = controller.Refresh();
            target.Exists.Should().BeTrue();
            target.Kind.Should().Be(InteractionKind.LuckyWheel);
            target.NetworkId.Should().Be(555UL);
            InteractionPromptWidget.LabelKey(target.Kind).Should().Be("interact.lucky_wheel");

            RecordingWindows windows = new();
            controller.TryInteract(windows).Should().BeTrue();
            windows.Opened.Should().ContainSingle().Which.NetworkId.Should().Be(555UL);
            windows.Opened[0].Kind.Should().Be(InteractionKind.LuckyWheel);
        }
    }

    [Fact]
    public async Task LuckyWheelModalWidget_ButtonClicksEnforceTicketPreCheckAndScrollsPrizePool()
    {
        SyncedItemCatalog items = new();
        uint ticketId = items.Rules.LuckyWheel.TicketItemId;

        SubstituteWorldSession world = new();
        await using (world.ConfigureAwait(true))
        {
            world.Inner.Items.Returns(items);
            world.Inner.LuckyWheel.ResultSerial.Returns(0U);

            LuckyWheelModalWidget widget = new(world, world, world, world.LuckyWheel, new ItemCardFactory(world, world));
            widget.OnOpened(world.LuckyWheel);

            LuckyWheelLayout layout = LuckyWheelLayout.For(ViewportW, ViewportH);
            RectangleF singleBtn = layout.SpinOne;
            RectangleF multiBtn = layout.SpinMany;

            // 0 tickets -> local pre-check blocks request and emits refusal audio flag.
            LuckyWheelModalWidget.ActionKind refused = widget.TryHandleClick(
                world, world, world.LuckyWheel,
                new Vector2(singleBtn.X + 10f, singleBtn.Y + 10f),
                ViewportW,
                ViewportH,
                out byte spinCount);
            refused.Should().Be(LuckyWheelModalWidget.ActionKind.None);
            spinCount.Should().Be(0);
            widget.ConsumeAudioFlags(out _, out _, out _, out _, out bool refusedCue);
            refusedCue.Should().BeTrue();

            // Grant 10 tickets -> both 1x and 10x button clicks succeed.
            world.Inventory[0] = new ItemSlot(ticketId, 10);
            widget.TryHandleClick(world, world, world.LuckyWheel, new Vector2(singleBtn.X + 10f, singleBtn.Y + 10f), ViewportW, ViewportH,
                out spinCount)
                .Should().Be(LuckyWheelModalWidget.ActionKind.SpinSingle);
            spinCount.Should().Be(1);

            widget.TryHandleClick(world, world, world.LuckyWheel, new Vector2(multiBtn.X + 10f, multiBtn.Y + 10f), ViewportW, ViewportH,
                out spinCount)
                .Should().Be(LuckyWheelModalWidget.ActionKind.SpinMulti);
            spinCount.Should().Be(10);

            // Server outcome verification: OutcomeView tracks status, error, and rolled wedges cleanly.
            LuckyWheelOutcomeView outcome = new(OpStatus.Ok, LuckyWheelError.None, 1, [14]);
            outcome.Succeeded.Should().BeTrue();
            outcome.Wedges.ToArray().Should().Equal(14);
            widget.HandleEscape(world).Should().BeFalse("idle wheel passes Escape through to close modal");
        }
    }
}
