// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Synced;
using Carbon.App.Abstractions.Session;
using Carbon.App.Hud.Character.Attributes;
using Carbon.App.Hud.Character.Skills;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Ui.Controls.Layout;
using Carbon.App.VectorArt;
using Carbon.App.Gameplay.Input;
using Carbon.App.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the Skill Master window lets a click do (ADR-080).</summary>
public sealed class SkillMasterWindowTests
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly IWorldSession _world = QuietWorld.For<IWorldSession>();

    public SkillMasterWindowTests()
    {
        SyncedSkillCatalog skills = new();
        SyncedProgressionConfig progression = new();
        progression.Apply(ShippedConfig.Catalog("progression")).Should().BeTrue();
        _world.Skills.Returns(skills);
        _world.Progression.Returns(progression);
        _world.Growth.TrainingSkillId.Returns(SkillCatalog.WhirlwindId);
        _world.Growth.TrainingTargetRank.Returns((byte)2);
        _world.Growth.TrainingFinishUtcMs.Returns(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 1_000_000L);
    }

    [Theory]
    [InlineData(0L, "None")]
    [InlineData(1_000_000L, "SkipWithDiamonds")]
    public void Finish_IsClickableOnlyWhenTheDiamondsCoverIt(long diamonds, string expected)
    {
        _world.LocalPlayerDiamonds.Returns(diamonds);
        SkillDrill.Of(_world, _world).Diamonds.Should().BePositive();

        this.Click(static l => l.SkipButton).ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData(SkillTrainingOp.Cancel)]
    [InlineData(SkillTrainingOp.SkipWithDiamonds)]
    public void Confirmation_SaysYesOnlyFromTheConfirmButton(SkillTrainingOp operation)
    {
        _world.LocalPlayerDiamonds.Returns(1_000_000L);
        TrainingQuestion question = new(_world, _world);
        UiDialogLayout dialog = UiDialogLayout.For(Width, Height, hasCell: false, hasStepper: false);
        bool Press(RectangleF button, double now) => question.Click(_world, _world, new Vector2(button.X + 1f, button.Y + 1f), Width, Height, now);

        question.Open(operation, SkillCatalog.WhirlwindId, now: 1.0);
        Press(dialog.Cancel, 2.0).Should().BeFalse();
        question.IsOpen.Should().BeFalse();

        question.Open(operation, SkillCatalog.WhirlwindId, now: 3.0);
        Press(dialog.Confirm, 3.1).Should().BeFalse("the second half of a double click spends nothing");
        question.IsOpen.Should().BeTrue();
        Press(dialog.Confirm, 4.0).Should().BeTrue();
        question.IsOpen.Should().BeFalse("it asks once");
    }

    [Fact]
    public void Window_CancelsATraining_OnlyAfterTheQuestionIsAnswered()
    {
        HudUiState state = new();
        using HudOverlayRenderer hud = new(_world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), state);
        hud.SkillMasterWindow.Open(9UL);
        ManualClock clock = new();
        hud.SkillMasterWindow.Time = clock;
        RectangleF cancel = SkillWindowLayout.For(Width, Height, strip: false).CancelButton;
        RectangleF confirm = UiDialogLayout.For(Width, Height, hasCell: false, hasStepper: false).Confirm;

        void Press(RectangleF button)
        {
            HudWindowInput press = new(new Vector2(button.X + 1f, button.Y + 1f), Width, Height, LeftPressed: true);
            hud.Input.DeliverInput(in press);
        }

        Press(cancel);
        _world.Growth.DidNotReceiveWithAnyArgs().TryCancelSkillTraining(default);
        clock.Advance(TimeSpan.FromSeconds(1.0));
        Press(confirm);

        _ = _world.Growth.Received(1).TryCancelSkillTraining(9UL);
    }

    [Fact]
    public void Escape_OnTheQuestion_ClosesItAndKeepsTheWindow()
    {
        HudUiState state = new();
        using HudOverlayRenderer hud = new(_world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), state);
        hud.SkillMasterWindow.Open(9UL);
        RectangleF cancel = SkillWindowLayout.For(Width, Height, strip: false).CancelButton;
        HudWindowInput press = new(new Vector2(cancel.X + 1f, cancel.Y + 1f), Width, Height, LeftPressed: true);
        hud.Input.DeliverInput(in press);
        IWorldSession session = QuietWorld.For<IWorldSession>();
        GameplayHotkeyRouter router = new(
            session, session.Pets, session, hud, state);
        DesktopInputFrame escape = default(DesktopInputFrame) with { EscapePressed = true };

        router.RouteEscape(in escape);
        hud.SkillMasterWindow.IsOpen.Should().BeTrue("the question closes first");
        router.RouteEscape(in escape);

        hud.SkillMasterWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Confirmation_OfATrainingThatEnded_DoesNothing()
    {
        TrainingQuestion question = new(_world, _world);
        question.Open(SkillTrainingOp.Cancel, SkillCatalog.WhirlwindId, now: 1.0);
        _world.Growth.TrainingSkillId.Returns((ushort)0);
        RectangleF confirm = UiDialogLayout.For(Width, Height, hasCell: false, hasStepper: false).Confirm;

        question.Click(_world, _world, new Vector2(confirm.X + 1f, confirm.Y + 1f), Width, Height, now: 2.0).Should().BeFalse();
    }

    private SkillMasterModalWidget.ActionKind Click(Func<SkillWindowLayout, RectangleF> button)
    {
        RectangleF rect = button(SkillWindowLayout.For(Width, Height, strip: false));
        return new SkillMasterModalWidget(_world, _world).TryHandleClick(_world, _world, new Vector2(rect.X + 1f, rect.Y + 1f), Width, Height, out _);
    }
}
