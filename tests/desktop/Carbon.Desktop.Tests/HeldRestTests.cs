// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Characters.Equipment;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Compilation.World;
using Carbon.Desktop.VectorArt.Compiled;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class HeldRestTests
{
    private const float QuarterTurn = MathF.PI / 4f;

    [Fact]
    public void ShippedItems_EveryWeaponAndTool_NamesHowItIsCarried()
    {
        (uint Item, HeldRestStyle Carried)[] expected =
        [
            (3, HeldRestStyle.Sword), (1, HeldRestStyle.Shoulder), (2, HeldRestStyle.Shoulder), (24, HeldRestStyle.Bow),
            (25, HeldRestStyle.Staff), (13, HeldRestStyle.Free),
        ];
        foreach ((uint item, HeldRestStyle carried) in expected)
        {
            HeroArt.Library.TryGetItem(item, out CompiledItemVectorArt? art).Should().BeTrue();
            art!.HeldRest.Should().Be(carried, $"item {item}");
        }

        string[] weapons = ["Melee Weapon", "Heavy Weapon", "Timber Tool", "Mining Tool", "Builder Tool", "Pickaxe", "Staff", "Ranged Bow"];
        string items = Path.Combine(VectorArtValidator.TryFindArtRootDirectory()!, "items");
        foreach (string file in Directory.GetFiles(items, "*.cvg.json"))
        {
            CompiledItemVectorArt art = ItemArtCompiler.Compile(file);
            if (Array.Exists(weapons, w => art.CategoryLabel.EndsWith(w, StringComparison.Ordinal)))
            {
                art.HeldRest.Should().NotBe(HeldRestStyle.Free, Path.GetFileName(file));
            }
        }
    }

    [Fact]
    public void Compile_AnUnknownHeldRest_IsRejected()
    {
        string file = Path.Combine(VectorArtValidator.TryFindArtRootDirectory()!, "items", "iron_sword.cvg.json");
        string odd = Path.Combine(Path.GetTempPath(), $"odd_sword_{Guid.NewGuid():N}.cvg.json");
        File.WriteAllText(odd, File.ReadAllText(file).Replace("\"sword\"", "\"juggled\"", StringComparison.Ordinal));
        try
        {
            Action compile = () => ItemArtCompiler.Compile(odd);

            compile.Should().Throw<InvalidDataException>().WithMessage("*juggled*");
        }
        finally
        {
            File.Delete(odd);
        }
    }

    [Fact]
    public void Rotation_ASwordFacingEast_PointsUpAndForwardAtSixtyTwoDegrees()
    {
        // Item art points up-right by 45 degrees, so the blade's angle is the rotation less a quarter turn.
        float tip = HeldRest.Rotation(HeldRestStyle.Sword, RigView.Side, mirrored: false) - QuarterTurn;

        (tip * 180f / MathF.PI).Should().BeApproximately(-62f, 0.01f);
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
