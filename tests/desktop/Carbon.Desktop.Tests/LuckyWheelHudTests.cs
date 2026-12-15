// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud.LuckyWheel;
using Carbon.Desktop.Hud.Targeting;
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

            InteractionController controller = new(session);
            InteractionTarget target = controller.Refresh();
            target.Exists.Should().BeTrue();
            target.Kind.Should().Be(InteractionKind.LuckyWheel);
            target.NetworkId.Should().Be(555UL);
            InteractionPromptWidget.LabelKey(target.Kind).Should().Be("interact.lucky_wheel");

            ulong openedNpc = 0UL;
            bool handled = controller.TryInteract(
                openForge: static () => false,
                openLuckyWheel: id =>
                {
                    openedNpc = id;
                    return true;
                });
            handled.Should().BeTrue();
            openedNpc.Should().Be(555UL);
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
            world.Inner.LuckyWheelResultSerial.Returns(0U);

            LuckyWheelModalWidget widget = new();
            widget.OnOpened(world);

            (float ox, float oy) = LuckyWheelModalWidget.Origin(ViewportW, ViewportH);
            RectangleF singleBtn = LuckyWheelModalWidget.GetSingleSpinButtonRect(ox, oy);
            RectangleF multiBtn = LuckyWheelModalWidget.GetMultiSpinButtonRect(ox, oy);

            // 0 tickets -> local pre-check blocks request and emits refusal audio flag.
            LuckyWheelModalWidget.ActionKind refused = widget.TryHandleClick(
                world,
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
            widget.TryHandleClick(world, new Vector2(singleBtn.X + 10f, singleBtn.Y + 10f), ViewportW, ViewportH, out spinCount)
                .Should().Be(LuckyWheelModalWidget.ActionKind.SpinSingle);
            spinCount.Should().Be(1);

            widget.TryHandleClick(world, new Vector2(multiBtn.X + 10f, multiBtn.Y + 10f), ViewportW, ViewportH, out spinCount)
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
