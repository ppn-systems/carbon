// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Input;
using Carbon.Desktop.Gameplay.Repair;
using Carbon.Desktop.Gameplay.Input;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Progression.Skills;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the Skill Master window lets a click do (ADR-080).</summary>
public sealed class SkillMasterWindowTests
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly IWorldReadModel _world = Substitute.For<IWorldReadModel>();

    public SkillMasterWindowTests()
    {
        SyncedSkillCatalog skills = new();
        SyncedProgressionConfig progression = new();
        progression.Apply(ShippedConfig.Catalog("progression")).Should().BeTrue();
        _world.Skills.Returns(skills);
        _world.Progression.Returns(progression);
        _world.LocalTrainingSkillId.Returns(SkillCatalog.WhirlwindId);
        _world.LocalTrainingTargetRank.Returns((byte)2);
        _world.LocalTrainingFinishUtcMs.Returns(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 1_000_000L);
    }

    [Theory]
    [InlineData(0L, "None")]
    [InlineData(1_000_000L, "SkipWithDiamonds")]
    public void Finish_IsClickableOnlyWhenTheDiamondsCoverIt(long diamonds, string expected)
    {
        _world.LocalPlayerDiamonds.Returns(diamonds);
        SkillMasterModalWidget.SkipCost(_world).Should().BePositive();

        this.Click(SkillMasterModalWidget.GetSkipButtonRect).ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData(SkillTrainingOp.Cancel)]
    [InlineData(SkillTrainingOp.SkipWithDiamonds)]
    public void Confirmation_SaysYesOnlyFromTheConfirmButton(SkillTrainingOp operation)
    {
        _world.LocalPlayerDiamonds.Returns(1_000_000L);
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(Width, Height);
        RectangleF popup = TrainingConfirmPopupWidget.GetPopupRect(in layout);
        RectangleF back = TrainingConfirmPopupWidget.GetBackButtonRect(in popup, layout.Scale);
        RectangleF confirm = TrainingConfirmPopupWidget.GetConfirmButtonRect(in popup, layout.Scale);
        TrainingConfirmPopupWidget dialog = new();

        dialog.Open(operation, SkillCatalog.WhirlwindId);
        dialog.HandleClick(_world, new Vector2(back.X + 1f, back.Y + 1f), in layout).Should().BeFalse();
        dialog.IsOpen.Should().BeFalse();

        dialog.Open(operation, SkillCatalog.WhirlwindId);
        dialog.HandleClick(_world, new Vector2(confirm.X + 1f, confirm.Y + 1f), in layout).Should().BeTrue();
        dialog.IsOpen.Should().BeFalse("it asks once");
    }

    [Fact]
    public void Window_CancelsATraining_OnlyAfterTheQuestionIsAnswered()
    {
        HudUiState state = new() { ShowSkillMasterModal = true, SkillMasterNpcNetworkId = 9UL };
        using HudOverlayRenderer hud = new(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), state, uiSettings: new UiSettings());
        IGameplayController controller = Substitute.For<IGameplayController>();
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(Width, Height);
        RectangleF popup = TrainingConfirmPopupWidget.GetPopupRect(in layout);
        RectangleF cancel = SkillMasterModalWidget.GetCancelButtonRect(in layout);
        RectangleF confirm = TrainingConfirmPopupWidget.GetConfirmButtonRect(in popup, layout.Scale);

        void Press(RectangleF button) => hud.Input.RouteWindowClick(
            _world, controller, Substitute.For<ITraderSession>(), Substitute.For<Carbon.Desktop.Abstractions.Social.ISocialSession>(), new Vector2(button.X + 1f, button.Y + 1f), leftClickPressed: true, Width, Height);

        Press(cancel);
        controller.ReceivedCalls().Should().BeEmpty("the window asks first");
        Press(confirm);

        _ = controller.Received(1).TrySkillTraining(9UL, SkillCatalog.WhirlwindId, SkillTrainingOp.Cancel);
    }

    [Fact]
    public void Escape_OnTheQuestion_ClosesItAndKeepsTheWindow()
    {
        HudUiState state = new() { ShowSkillMasterModal = true, SkillMasterNpcNetworkId = 9UL };
        using HudOverlayRenderer hud = new(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), state, uiSettings: new UiSettings());
        IGameplayController controller = Substitute.For<IGameplayController>();
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(Width, Height);
        RectangleF cancel = SkillMasterModalWidget.GetCancelButtonRect(in layout);
        _ = hud.Input.RouteWindowClick(_world, controller, Substitute.For<ITraderSession>(), Substitute.For<Carbon.Desktop.Abstractions.Social.ISocialSession>(), new Vector2(cancel.X + 1f, cancel.Y + 1f), leftClickPressed: true, Width, Height);
        IWorldSession session = Substitute.For<IWorldSession>();
        GameplayHotkeyRouter router = new(
            session, hud, state, new InventoryInputController(session), new RepairInteraction(session, state, new DesktopOptions(), hud.UiScale), static () => { });
        DesktopInputFrame escape = default(DesktopInputFrame) with { EscapePressed = true };

        router.RouteEscape(in escape);
        state.ShowSkillMasterModal.Should().BeTrue("the question closes first");
        router.RouteEscape(in escape);

        state.ShowSkillMasterModal.Should().BeFalse();
    }

    [Fact]
    public void Confirmation_OfATrainingThatEnded_DoesNothing()
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(Width, Height);
        RectangleF popup = TrainingConfirmPopupWidget.GetPopupRect(in layout);
        RectangleF confirm = TrainingConfirmPopupWidget.GetConfirmButtonRect(in popup, layout.Scale);
        TrainingConfirmPopupWidget dialog = new();
        dialog.Open(SkillTrainingOp.Cancel, SkillCatalog.WhirlwindId);
        _world.LocalTrainingSkillId.Returns((ushort)0);

        dialog.HandleClick(_world, new Vector2(confirm.X + 1f, confirm.Y + 1f), in layout).Should().BeFalse();
    }

    private SkillMasterModalWidget.ActionKind Click(LayoutRect button)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(Width, Height);
        RectangleF rect = button(in layout);
        return new SkillMasterModalWidget().TryHandleClick(_world, new Vector2(rect.X + 1f, rect.Y + 1f), Width, Height, out _);
    }

    private delegate RectangleF LayoutRect(in PlayerModalLayout layout);
}
