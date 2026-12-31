// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Entities.Pets;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Hud.Activities.Pets;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Desktop.Hud.Windows.Menus;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the redrawn pet window shows and asks (prompt 334).</summary>
[Collection("GameText")]
public sealed class PetWindowLookTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private static readonly PetSlotView s_pet = new(101, PetTrait.Fetch, 9, 0U, 360U, 40, 100, null);

    private readonly SubstituteWorldSession _session = new();
    private readonly ManualClock _clock = new();
    private readonly IPetSession _pets = Substitute.For<IPetSession>();
    private readonly HudOverlayRenderer _hud;

    public PetWindowLookTests()
    {
        _pets.View.Returns(View(1U, PetResult.None, s_pet, s_pet));
        _session.Inner.Items.Returns(new SyncedItemCatalog());
        _session.Inner.Pets.Returns(_pets);
        _hud = new HudOverlayRenderer(
            Substitute.For<IGraphicsDevice>(), string.Empty, Substitute.For<IVectorArtLibrary>(), new HudUiState(),
            time: _clock);
        this.Window.Open(_session.Pets);
    }

    private PetsWindow Window => _hud.PetsWindow;

    private static PetWindowLayout Layout => PetWindowLayout.For(Width, Height);

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void Feed_WithAnEmptyHand_IsOff()
    {
        _ = this.Window.HandlePointer(_session, new HudWindowInput(Layout.Feed.Center, Width, Height, LeftPressed: true));

        _pets.ReceivedCalls().Should().NotContain(static c => c.GetMethodInfo().Name.StartsWith("Try", StringComparison.Ordinal));
        this.Focus().Should().NotContain(Layout.Feed);

        _session.Inventory[0] = new ItemSlot(4U, 1);
        this.Focus().Should().Contain(Layout.Feed);
    }

    [Fact]
    public void Tab_StopsOnlyOnThePetsAndWhatCanBePressed() => this.Focus().Should().Equal(
        Layout.Cell(0), Layout.Cell(1), Layout.Release, Layout.Primary, Layout.Close);

    [Fact]
    public void EveryPlace_LiesInsideTheWindow_AndNoneOverAnother()
    {
        PetWindowLayout layout = Layout;
        RectangleF[] places =
        [
            .. Enumerable.Range(0, PetWindowLayout.Cells).Select(layout.Cell),
            layout.FreeLine, layout.Release, layout.Stage, layout.Name, layout.Trait,
            .. Enumerable.Range(0, PetWindowLayout.Gauges).Select(layout.Gauge),
            layout.Reason, layout.Primary, layout.FeedCell, layout.Feed,
        ];

        places.Should().OnlyContain(p => p.X >= layout.Window.X && p.Right <= layout.Window.Right && p.Bottom <= layout.Window.Bottom);
        places.Should().OnlyContain(p => places.Count(o => o.X < p.Right && p.X < o.Right && o.Y < p.Bottom && p.Y < o.Bottom) == 1);
    }

    [Fact]
    public void AMeal_IsSeenOnThePetThatAte_AndALevelOnThePetThatGrew()
    {
        PetMoments moments = new();
        moments.Follow(View(1U, PetResult.None, s_pet, s_pet), 0f);
        moments.Follow(View(2U, PetResult.Fed, s_pet, s_pet with { Fullness = 80 }), 1f);

        (moments.Result, moments.Slot).Should().Be((PetResult.Fed, 1));
        ThingStageStyle style = default;
        moments.Lift(1, 1f + (PetMoments.FedSeconds * 0.5f), in style).Should().Be(6f);
        moments.Lift(0, 1f + (PetMoments.FedSeconds * 0.5f), in style).Should().Be(0f);
        moments.Fullness(1, 80, 1f, in style).Should().BeApproximately(0.4f, 0.001f, "the bar starts where it was");
        ThingStageStyle still = style with { ReduceMotion = true };
        moments.Lift(1, 1f + (PetMoments.FedSeconds * 0.5f), in still).Should().Be(0f);
        moments.Fullness(1, 80, 1f, in still).Should().Be(0.8f);

        moments.Follow(View(3U, PetResult.LevelUp, s_pet with { Level = 10 }, s_pet with { Fullness = 80 }), 2f);

        (moments.Result, moments.Slot).Should().Be((PetResult.LevelUp, 0));
        moments.Follow(View(3U, PetResult.LevelUp, s_pet with { Level = 10 }, s_pet), 2f + PetMoments.LevelSeconds);
        moments.Result.Should().Be(PetResult.None);
    }

    [Fact]
    public void AWindowOpenedLater_TellsNothingAgain()
    {
        this.Window.Moments.Follow(View(1U, PetResult.None, s_pet), 0f);
        this.Window.Open(_session.Pets);

        this.Window.Moments.Follow(View(2U, PetResult.Fed, s_pet with { Fullness = 80 }), 1f);

        this.Window.Moments.Result.Should().Be(PetResult.None);
    }

    [Theory]
    [InlineData(1, 101)]
    [InlineData(2, 103)]
    public void TheQuestionAboutLettingGo_IsTakenBack_WhenAnotherPetStandsThere(int count, int species)
    {
        this.Press(Layout.Release.Center);
        this.Window.FocusPage.Should().Be(1, "the question stands");

        _pets.View.Returns(View(2U, PetResult.Released, [.. Enumerable.Repeat(s_pet with { Species = (ushort)species }, count)]));
        _clock.Advance(TimeSpan.FromSeconds(1));
        this.Press(Layout.Release.Center);

        _pets.ReceivedCalls().Should().NotContain(static c => c.GetMethodInfo().Name.StartsWith("Try", StringComparison.Ordinal));
    }

    private void Press(System.Numerics.Vector2 at) =>
        _ = this.Window.HandlePointer(_session, new HudWindowInput(at, Width, Height, LeftPressed: true));

    [Fact]
    public void APetIsLarger_FromTheLevelsTheWorldDrawsItLargerFrom()
    {
        PetStagePainter.SizeOf(9).Should().BeLessThan(PetStagePainter.SizeOf(10));
        PetStagePainter.SizeOf(19).Should().BeLessThan(PetStagePainter.SizeOf(20));
        PetSizes.StepOf(30).Should().Be(PetSizes.Count - 1);
    }

    private RectangleF[] Focus()
    {
        HudFocusTargets targets = new();
        this.Window.CollectFocus(targets, _session, Width, Height);
        return [.. Enumerable.Range(0, targets.Count).Select(i => targets[i])];
    }

    private static PetView View(uint serial, PetResult result, params PetSlotView[] pets) =>
        new(serial, result, PetPresence.Following, 0, 7UL, null, pets);
}
