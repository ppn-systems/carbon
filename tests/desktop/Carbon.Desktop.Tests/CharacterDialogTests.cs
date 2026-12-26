// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Progression.Config;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The character sheet and the questions it asks before Potential or an elixir is spent.</summary>
public sealed class CharacterDialogTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const PrimaryAttributeId Attack = PrimaryAttributeId.Attack;

    private readonly ProgressionConfig _config = ProgressionConfig.LoadShippedDefaults();
    private readonly SyncedProgressionConfig _progression = new();
    private readonly SubstituteWorldSession _session = new();
    private readonly HudUiState _state = new();
    private readonly ManualClock _clock = new();
    private readonly IGameplayController _controller = Substitute.For<IGameplayController>();
    private readonly HudOverlayRenderer _hud;

    public CharacterDialogTests()
    {
        byte[] bytes = File.ReadAllBytes(RepositoryPaths.ConfigFile("progression.json"));
        _ = _progression.Apply(new ConfigCatalog(1, [new ConfigCatalogEntry("progression", ConfigContentHash.Compute(bytes), 1, bytes)]));
        _session.Inner.Progression.Returns(_progression);
        _session.Inner.LocalPlayerPower.Returns(1_000_000UL);
        _session.Inner.LocalPlayerPotential.Returns(10_000_000UL);
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state);
        _state.Windows.Open(_hud.PlayerWindow);
        _hud.CharacterTab.Time = _clock;
    }

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void Plus_AsksWhenMoreThanOneStepIsAffordable_AndOtherwiseBuysOne()
    {
        this.Press(Plus(Attack));
        _hud.CharacterTab.IsCharacterUpgradePopupOpen.Should().BeTrue();
        _controller.ReceivedCalls().Should().BeEmpty("the window asks first");

        _hud.CharacterTab.CloseCharacterUpgradePopup();
        _session.Inner.LocalPlayerPotential.Returns(_config.AttributeSteps.GetAttributeCost(Attack).ComputeBatchCost(0U, 1));
        this.Press(Plus(Attack));

        _hud.CharacterTab.IsCharacterUpgradePopupOpen.Should().BeFalse();
        _ = _controller.Received(1).TryAllocateCharacterPoint(PointAllocationKind.Attribute, (ushort)Attack, 1);
    }

    [Fact]
    public void Question_SpendsOnlyFromItsAction_AndNotOnTheSecondHalfOfADoubleClick()
    {
        UiDialogLayout dialog = Dialog(stepper: true);
        this.Press(Plus(Attack));
        _clock.Advance(TimeSpan.FromSeconds(0.1));
        this.Press(dialog.Confirm);
        _controller.ReceivedCalls().Should().BeEmpty();

        _clock.Advance(TimeSpan.FromSeconds(1.0));
        this.Press(dialog.Plus);
        this.Press(dialog.Plus);
        this.Press(dialog.Minus);
        _controller.ReceivedCalls().Should().BeEmpty("choosing an amount spends nothing");
        this.Press(dialog.Confirm);

        _ = _controller.Received(1).TryAllocateCharacterPoint(PointAllocationKind.Attribute, (ushort)Attack, 2);
        _hud.CharacterTab.IsCharacterUpgradePopupOpen.Should().BeFalse();
    }

    [Fact]
    public void Question_Max_TakesWhatThePotentialPaysFor()
    {
        AttributeCostConfig cost = _config.AttributeSteps.GetAttributeCost(Attack);
        _session.Inner.LocalPlayerPotential.Returns(cost.ComputeBatchCost(0U, 7) + 1UL);
        UiDialogLayout dialog = Dialog(stepper: true);
        this.Press(Plus(Attack));
        _clock.Advance(TimeSpan.FromSeconds(1.0));

        this.Press(dialog.Max);
        this.Press(dialog.Confirm);

        _ = _controller.Received(1).TryAllocateCharacterPoint(PointAllocationKind.Attribute, (ushort)Attack, 7);
    }

    [Theory]
    [InlineData(0UL, 0)]
    [InlineData(1UL, 0)]
    [InlineData(ulong.MaxValue, 40)]
    public void Affordable_StaysInsideTheLimit(ulong potential, int expected) =>
        AttributeQuestion.Affordable(_config.AttributeSteps.GetAttributeCost(Attack), 0U, 40, potential).Should().Be(expected);

    [Fact]
    public void Question_Cancel_ClosesItAndKeepsTheSheet()
    {
        this.Press(Plus(Attack));
        this.Press(Dialog(stepper: true).Cancel);

        _hud.CharacterTab.IsCharacterUpgradePopupOpen.Should().BeFalse();
        _hud.PlayerWindow.IsOpen.Should().BeTrue();
        _controller.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public void Respec_NeedsAnElixir_AndSpendsOnlyFromItsAction()
    {
        _session.Inner.GetAttributePoints(Attack).Returns(4U);
        UiDialogLayout dialog = Dialog(stepper: false);
        this.Press(CharacterSheetLayout.For(Width, Height).RespecButton);
        _hud.CharacterTab.IsCharacterRespecPopupOpen.Should().BeTrue();
        _clock.Advance(TimeSpan.FromSeconds(1.0));
        this.Press(dialog.Confirm);
        _controller.ReceivedCalls().Should().BeEmpty("there is no elixir");

        _session.Inner.IsLocalPlayerCreative.Returns(true);
        this.Press(dialog.Confirm);

        _ = _controller.Received(1).TryRespecAttributes();
        _hud.CharacterTab.IsCharacterRespecPopupOpen.Should().BeFalse();
    }

    [Fact]
    public void Respec_AsksForTheExactRefund()
    {
        _session.Inner.GetAttributePoints(Attack).Returns(4U);
        _session.Inner.GetAttributePoints(PrimaryAttributeId.MaxHealth).Returns(6U);

        AttributeRespec.ComputeRefundPotential(_session, _config).Should().Be(
            _config.AttributeSteps.GetAttributeCost(Attack).ComputeBatchCost(0U, 4U) +
            _config.AttributeSteps.GetAttributeCost(PrimaryAttributeId.MaxHealth).ComputeBatchCost(0U, 6U));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Keyboard_ReachesCancelBeforeAnythingThatSpends(bool respec)
    {
        _session.Inner.GetAttributePoints(Attack).Returns(4U);
        this.Press(respec ? CharacterSheetLayout.For(Width, Height).RespecButton : Plus(Attack));
        HudFocusTargets targets = new();
        UiDialogLayout dialog = Dialog(stepper: !respec);

        _hud.CharacterTab.CollectFocus(targets, _session, Width, Height);

        targets[0].Should().Be(dialog.Cancel);
        targets[^1].Should().Be(dialog.Confirm);
    }

    [Fact]
    public void Sheet_EveryAttributeAndNumberStandsInItsCard()
    {
        CharacterSheetLayout layout = CharacterSheetLayout.For(Width, Height);
        int last = CharacterStatsPreview.Attributes.Length - 1;

        layout.Window.PanelW.Should().Be(568f);
        layout.Window.PanelH.Should().Be(516f);
        layout.AttributeRow(last).Bottom.Should().BeLessThanOrEqualTo(layout.RightCard.Bottom);
        layout.StatRow(CharacterStatsPreview.DisplayRowCount + 2, groupsAbove: 2).Bottom.Should().BeLessThanOrEqualTo(layout.LeftCard.Bottom);
    }

    private static UiDialogLayout Dialog(bool stepper) =>
        UiDialogLayout.For(Width, Height, hasCell: false, hasStepper: stepper, hasMax: stepper);

    private static RectangleF Plus(PrimaryAttributeId attribute) =>
        CharacterSheetLayout.For(Width, Height).Plus(CharacterStatsPreview.Attributes.ToList().IndexOf(attribute));

    private void Press(RectangleF button)
    {
        _hud.PlayerWindow.ActiveTab = PlayerModalTab.Character;
        HudPointer pointer = new(
            _session, _controller, Substitute.For<ITraderSession>(), Substitute.For<ISocialSession>(),
            new Vector2(button.X + 1f, button.Y + 1f), Width, Height);
        _ = _hud.CharacterTab.HandlePointer(in pointer);
    }
}
