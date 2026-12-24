// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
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

    private SkillMasterModalWidget.ActionKind Click(LayoutRect button)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(Width, Height);
        RectangleF rect = button(in layout);
        return new SkillMasterModalWidget().TryHandleClick(_world, new Vector2(rect.X + 1f, rect.Y + 1f), Width, Height, out _);
    }

    private delegate RectangleF LayoutRect(in PlayerModalLayout layout);
}
