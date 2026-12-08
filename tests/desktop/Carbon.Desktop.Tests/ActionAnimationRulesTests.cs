// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Player;
using FluentAssertions;
using Xunit;
using Carbon.Items.Progression.Skills;

namespace Carbon.Desktop.Tests;

public sealed class ActionAnimationRulesTests
{
    [Theory]
    [InlineData(SkillAnimationArchetype.SpinSlash, ActionAnimationKind.SpinSlash)]
    [InlineData(SkillAnimationArchetype.ArcaneWave, ActionAnimationKind.ArcaneWave)]
    [InlineData(SkillAnimationArchetype.LightningStrike, ActionAnimationKind.LightningStrike)]
    [InlineData(SkillAnimationArchetype.GuardAegis, ActionAnimationKind.GuardAegis)]
    [InlineData(SkillAnimationArchetype.BladeEdge, ActionAnimationKind.SelfAura)]
    [InlineData(SkillAnimationArchetype.SelfAura, ActionAnimationKind.SelfAura)]
    public void MapSkillAnimKind_SkillArchetype_PicksAnimation(SkillAnimationArchetype anim, ActionAnimationKind expected) =>
        ActionAnimationRules.MapSkillAnimKind(anim).Should().Be(expected, "weapon-family skill archetypes fall back to the aura cast");

    [Theory]
    [InlineData(ActionAnimationKind.ConsumeItem, 0.56f)]
    [InlineData(ActionAnimationKind.EarthSlam, 0.46f)]
    [InlineData(ActionAnimationKind.SpinSlash, 0.42f)]
    [InlineData(ActionAnimationKind.GuardAegis, 0.48f)]
    public void ResolveActionDuration_NonHeroAttack_KeepsFixedLength(ActionAnimationKind kind, float expected) =>
        ActionAnimationRules.ResolveActionDuration(kind, 0).Should().BeApproximately(expected, 1e-6f, "skills and item use have no hero attack timing");
}
