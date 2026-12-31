// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Painting;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Forged gear that stays metal (prompt 145): metal fills take a three-value ramp, everything else and the outline stay
/// as authored, a rim sits outside the outline from +4, and reduced flashes leave only the ramp.
/// </summary>
public sealed class ForgeLookTests
{
    private static readonly VectorArtLibrary s_art =
        VectorArtLibrary.LoadOrDefault() ?? throw new InvalidOperationException("resources/art must be available");

    // Iron's authored values: a shade, the base and a highlight.
    private static readonly ColorRgba s_ironShade = new(82, 99, 123, 255);
    private static readonly ColorRgba s_ironBase = new(148, 163, 184, 255);
    private static readonly ColorRgba s_ironLight = new(225, 229, 235, 255);

    [Theory]
    [InlineData(4, "2E4A78", "6FA0E8", "D6E8FF")]
    [InlineData(6, "2E4A78", "6FA0E8", "D6E8FF")]
    [InlineData(7, "3F2A6B", "9A6BE0", "EAD9FF")]
    [InlineData(9, "6B3410", "E08A2C", "FFE0A8")]
    [InlineData(10, "6E4A0A", "F2BE3A", "FFF6C8")]
    public void Ramp_Metal_KeepsThreeValuesInTheBandColours(byte level, string shade, string middle, string light)
    {
        ItemArtTint tint = EnhancementTierStyles.Get(level).Tint;

        Hex(tint.ApplyFill(s_ironShade)).Should().Be(shade);
        Hex(tint.ApplyFill(s_ironBase)).Should().Be(middle);
        Hex(tint.ApplyFill(s_ironLight)).Should().Be(light);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Ramp_LowBand_ChangesOnlyTheLightValue(byte level)
    {
        ItemArtTint tint = EnhancementTierStyles.Get(level).Tint;

        tint.ApplyFill(s_ironShade).Should().Be(s_ironShade);
        tint.ApplyFill(s_ironBase).Should().Be(s_ironBase);
        Hex(tint.ApplyFill(s_ironLight)).Should().Be("F8FCFF");
    }

    [Fact]
    public void Ramp_WoodLeatherGemsAndOutline_StayAuthoredAtEveryLevel()
    {
        ColorRgba[] coloured = [new(154, 98, 50, 255), new(139, 90, 52, 255), new(56, 189, 248, 255)];
        ColorRgba outline = new(15, 23, 42, 255);
        for (byte level = 1; level <= EnhancementTierStyles.MaxLevel; level++)
        {
            ref readonly EnhancementTierStyle style = ref EnhancementTierStyles.Get(level);
            ItemArtTint tint = style.Tint;
            style.EdgeAmount.Should().Be(0f, "the authored dark outline stays");
            tint.ApplyOutline(outline).Should().Be(outline);
            tint.WithBrighten(0.6f).ApplyOutline(outline).Should().Be(outline, "the sweep does not wash the outline out");
            foreach (ColorRgba color in coloured)
            {
                tint.ApplyFill(color).Should().Be(color);
            }
        }
    }

    [Fact]
    public void Sweep_LiftsOnlyTheLightValueAndAtMostSixTenths()
    {
        EnhancementTierStyle style = EnhancementTierStyles.Get(10);
        ItemArtTint lit = style.Tint.WithBrighten(0.6f);

        lit.ApplyFill(s_ironBase).Should().Be(style.Tint.ApplyFill(s_ironBase));
        lit.ApplyFill(s_ironShade).Should().Be(style.Tint.ApplyFill(s_ironShade));
        lit.ApplyFill(s_ironLight).B.Should().BeGreaterThan(style.Tint.ApplyFill(s_ironLight).B);
        foreach (EnhancementTierStyle row in EnhancementTierStyles.All)
        {
            for (float t = 0f; t < 4f; t += 0.05f)
            {
                ForgeSheen.GetSweep(in row, t).Strength.Should().BeLessThanOrEqualTo(0.6f);
            }
        }
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 110)]
    [InlineData(6, 110)]
    [InlineData(7, 140)]
    [InlineData(8, 140)]
    [InlineData(9, 190)]
    [InlineData(10, 230)]
    public void Rim_Opacity_FollowsTheBand(byte level, byte alpha) =>
        ForgeRim.AlphaAt(EnhancementTierStyles.Get(level), 0f).Should().Be(alpha);

    [Fact]
    public void Rim_AtTen_BreathesOverOnePointSixSeconds()
    {
        EnhancementTierStyle top = EnhancementTierStyles.Get(10);

        ForgeRim.AlphaAt(in top, 0.8f).Should().BeLessThan(ForgeRim.AlphaAt(in top, 0f));
        ForgeRim.AlphaAt(in top, 1.6f).Should().Be(ForgeRim.AlphaAt(in top, 0f));
        EnhancementTierStyle nine = EnhancementTierStyles.Get(9);
        ForgeRim.AlphaAt(in nine, 0.8f).Should().Be(ForgeRim.AlphaAt(in nine, 0f), "only +10 breathes");
    }

    [Fact]
    public void GearIcon_ForgedPlainItem_HasARimAndAnEnchantedOneHasItsAuraInstead()
    {
        using GeometryCapture capture = new();
        uint rim = GeometryCapture.Packed(EnhancementTierStyles.Get(8).Accent.WithAlpha(140));

        this.Colors(capture, 8, EnchantGlow.None, GraphicsQuality.High).Should().Contain(rim);
        this.Colors(capture, 8, new EnchantGlow(2, EnchantAuraKind.Defense), GraphicsQuality.High).Should().NotContain(rim);
        this.Colors(capture, 6, EnchantGlow.None, GraphicsQuality.High).Should().NotContain(rim);
    }

    [Fact]
    public void A_leather_boot_at_plus_five_differs_from_a_plain_one()
    {
        using GeometryCapture capture = new();
        s_art.TryGetItem(StarterGameCatalog.LeatherBoots, out CompiledItemVectorArt? boots).Should().BeTrue();

        List<uint> Icon(byte level) =>
            [.. capture.Draw(batch => GearIcon.Draw(batch, boots!, new Vector2(32f, 32f), 44f, level, EnchantGlow.None, 0f, GraphicsQuality.High)).Select(v => v.Color)];

        Icon(5).Should().NotEqual(Icon(0));
    }

    [Fact]
    public void GearIcon_AtLowQuality_ShowsTheRampAndNothingElse()
    {
        using GeometryCapture capture = new();
        uint rim = GeometryCapture.Packed(EnhancementTierStyles.Get(10).Accent.WithAlpha(230));
        int plain = this.Colors(capture, 0, EnchantGlow.None, GraphicsQuality.Low).Count;

        List<uint> low = this.Colors(capture, 10, EnchantGlow.None, GraphicsQuality.Low);

        low.Should().NotContain(rim).And.HaveCount(plain, "no rim and no sparkles are drawn");
    }

    [Fact]
    public void ForgeSheen_WithAnAura_DrawsNoRim()
    {
        using GeometryCapture capture = new();
        s_art.TryGetItem(StarterGameCatalog.IronSword, out CompiledItemVectorArt? sword).Should().BeTrue();
        uint rim = GeometryCapture.Packed(EnhancementTierStyles.Get(9).Accent.WithAlpha(190));

        List<uint> Forge(bool hasAura) =>
            [.. capture.Draw(batch => ForgeSheen.Draw(batch, sword!, new Vector2(32f, 32f), 2f, 0f, 9, 1f, 0f, GraphicsQuality.High, hasAura: hasAura)).Select(v => v.Color)];

        Forge(hasAura: false).Should().Contain(rim);
        Forge(hasAura: true).Should().NotContain(rim);
    }

    [Theory]
    [InlineData(0, false, true)]
    [InlineData(2, false, false)]
    [InlineData(0, true, false)]
    public void LootDrop_ForgedToNine_HasARimOnlyWithoutAuraAndWithFlashesAllowed(int enchantLines, bool reduceFlashes, bool rimmed)
    {
        using GeometryCapture capture = new();
        uint rim = GeometryCapture.Packed(EnhancementTierStyles.Get(9).Accent.WithAlpha(190));
        RemoteEntityView drop = new(1, EntityKind.LootDrop, string.Empty, new Vector2(32f, 32f), Vector2.Zero, 6f, 1f, 1f)
        {
            ArchetypeId = (ushort)StarterGameCatalog.IronSword,
            WeaponUpgradeLevel = 9,
            WeaponEnchantLines = enchantLines == 0 ? (byte)0 : new EnchantGlow((byte)enchantLines, EnchantAuraKind.Defense).Pack(),
        };

        List<uint> drawn = [.. capture.Draw(
            batch =>
            {
                batch.MinLineThickness = 1f;
                LootDropRenderer.Draw(batch, s_art, in drop, new LootLook(ItemRarity.Common, LootPose.Lying, 0f, reduceFlashes));
            }).Select(v => v.Color)];

        drawn.Contains(rim).Should().Be(rimmed);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void HeldWeapon_ForgedToNine_HasARimOnlyWithFlashesAllowed(bool reduceFlashes, bool rimmed)
    {
        using GeometryCapture capture = new();
        uint rim = GeometryCapture.Packed(EnhancementTierStyles.Get(9).Accent.WithAlpha(190));
        CompiledVectorRig hero = s_art.DefaultCharacterRig!;
        s_art.TryGetItem(StarterGameCatalog.IronSword, out CompiledItemVectorArt? sword).Should().BeTrue();

        List<uint> drawn = [.. capture.Draw(
            batch =>
            {
                batch.MinLineThickness = 1f;
                VectorRigRenderer.DrawEntityRig(batch, hero, new Vector2(64f, 96f), Direction8.South, "idle", 0f, isNormalized: false,
                    equippedItem: sword, equipment: new VisualEquipmentLoadout(WeaponUpgradeLevel: 9), reduceFlashes: reduceFlashes);
            }).Select(v => v.Color)];

        drawn.Contains(rim).Should().Be(rimmed);
    }

    [Fact]
    public void Quality_WithReducedFlashes_IsLow()
    {
        DisplaySettings display = new();

        ForgeSheen.QualityFor(display, GraphicsQuality.High).Should().Be(GraphicsQuality.High);
        display.ReduceFlashes = true;
        ForgeSheen.QualityFor(display, GraphicsQuality.High).Should().Be(GraphicsQuality.Low);
    }

    private List<uint> Colors(GeometryCapture capture, byte level, EnchantGlow glow, GraphicsQuality quality)
    {
        s_art.TryGetItem(StarterGameCatalog.IronSword, out CompiledItemVectorArt? sword).Should().BeTrue();
        IReadOnlyList<VertexColor> drawn = capture.Draw(batch => GearIcon.Draw(batch, sword!, new Vector2(32f, 32f), 44f, level, glow, 0f, quality));
        return [.. drawn.Select(v => v.Color)];
    }

    private static string Hex(ColorRgba c) => $"{c.R:X2}{c.G:X2}{c.B:X2}";
}
