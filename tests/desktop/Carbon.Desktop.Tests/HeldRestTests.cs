// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Characters;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class HeldRestTests
{
    private const float QuarterTurn = MathF.PI / 4f;

    [Fact]
    public void Of_TheShippedCategories_CarriesEachKindItsWay()
    {
        Style(3).Should().Be(HeldRestStyle.Sword);
        Style(1).Should().Be(HeldRestStyle.Shoulder);
        Style(2).Should().Be(HeldRestStyle.Shoulder);
        Style(24).Should().Be(HeldRestStyle.Bow);
        Style(25).Should().Be(HeldRestStyle.Staff);
        Style(13).Should().Be(HeldRestStyle.Free);

        static HeldRestStyle Style(uint item)
        {
            HeroArt.Library.TryGetItem(item, out VectorArt.CompiledItemVectorArt? art).Should().BeTrue();
            return HeldRest.Of(art!.CategoryLabel);
        }
    }

    [Fact]
    public void Rotation_ASwordFacingEast_PointsUpAndBackAtSixtyTwoDegrees()
    {
        // Item art points up-right by 45 degrees, so the blade's angle is the rotation less a quarter turn.
        float tip = HeldRest.Rotation(HeldRestStyle.Sword, RigView.Side, mirrored: false) - QuarterTurn;

        (tip * 180f / MathF.PI).Should().BeApproximately(-118f, 0.01f);
    }

    [Fact]
    public void Rotation_Mirrored_PointsTheOtherWayRound()
    {
        float east = HeldRest.Rotation(HeldRestStyle.Sword, RigView.Side, mirrored: false) - QuarterTurn;
        float west = HeldRest.Rotation(HeldRestStyle.Sword, RigView.Side, mirrored: true) - QuarterTurn;

        MathF.Cos(west).Should().BeApproximately(-MathF.Cos(east), 1e-4f);
        MathF.Sin(west).Should().BeApproximately(MathF.Sin(east), 1e-4f);
    }

    [Fact]
    public void Weight_AnAttack_LeavesTheRestPoseInFortyMilliseconds()
    {
        HeldRest.Weight(ActionState.None).Should().Be(1f);
        HeldRest.Weight(new ActionState(ActionAnimationKind.SwordSlash, 0.36f, 0.34f, Vector2.UnitX, 3U, 0)).Should().BeApproximately(0.5f, 1e-4f);
        HeldRest.Weight(new ActionState(ActionAnimationKind.SwordSlash, 0.36f, 0.30f, Vector2.UnitX, 3U, 0)).Should().Be(0f);
    }

    [Theory]
    [InlineData(HeroAttackStyle.Jab, 0.05f / 0.30f)]
    [InlineData(HeroAttackStyle.Hook, 0.07f / 0.34f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.07f / 0.36f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.07f / 0.36f)]
    [InlineData(HeroAttackStyle.Thrust, 0.06f / 0.36f)]
    [InlineData(HeroAttackStyle.Overhead, 0.11f / 0.42f)]
    [InlineData(HeroAttackStyle.BowShot, 0.10f / 0.36f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.09f / 0.38f)]
    public void Attacks_ContactFractions_AreUnchanged(HeroAttackStyle style, float contact) =>
        HeroAttackTiming.For(style).ContactFraction.Should().BeApproximately(contact, 1e-5f);
}
