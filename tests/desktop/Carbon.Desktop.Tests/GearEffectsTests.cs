// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Rendering.World.Actors;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Prompt #19 gear visuals: Forge recolours the item itself by level band (edge, steel-blue, violet with a sweep, amber,
/// radiant gold with sparkles); Enchant surrounds it with an aura coloured by the dominant category whose motes scale
/// with the line count; the per-frame effect math allocates nothing.
/// </summary>
public sealed class GearEffectsTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    [Fact]
    public void RemoteView_WithArmourFx_ProducesNonDefaultVisualArmorFx_AndNoneStaysDefault()
    {
        RemoteEntityView plain = new(1UL, EntityKind.Player, "A", Vector2.Zero, Vector2.Zero, 7f, 100f, 100f);
        WorldActorRenderer.ArmorFxOf(in plain).Should().Be(default(ArmorVfx));

        RemoteEntityView forged = plain with { ArmorFx = new ArmorVfx(1, 0x12, 4, 0x23, 7, 0x31, 10, 0x44) };
        ArmorVfx fx = WorldActorRenderer.ArmorFxOf(in forged);
        fx.Should().NotBe(default(ArmorVfx));
        (fx.HeadLevel, fx.HeadGlow, fx.ChestLevel, fx.ChestGlow, fx.LegsLevel, fx.LegsGlow, fx.FeetLevel, fx.FeetGlow)
            .Should().Be((1, 0x12, 4, 0x23, 7, 0x31, 10, 0x44));
        fx.Strongest.Lines.Should().BeGreaterThan(0);
    }

    [Fact]
    public void RemoteArmorFxMapping_AllocatesNothing()
    {
        RemoteEntityView forged = new(1UL, EntityKind.Player, "A", Vector2.Zero, Vector2.Zero, 7f, 100f, 100f) { ArmorFx = new ArmorVfx(1, 0x12, 4, 0x23, 7, 0x31, 10, 0x44) };
        _ = WorldActorRenderer.ArmorFxOf(in forged);
        long before = System.GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            _ = WorldActorRenderer.ArmorFxOf(in forged).Strongest;
        }

        (System.GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0);
    }

    [Theory]
    [InlineData(0, 0, false, false, 0)]
    [InlineData(1, 1, false, false, 0)]
    [InlineData(3, 1, false, false, 0)]
    [InlineData(4, 2, true, false, 0)]
    [InlineData(6, 2, true, false, 0)]
    [InlineData(7, 3, true, true, 0)]
    [InlineData(8, 3, true, true, 0)]
    [InlineData(9, 4, true, true, 0)]
    [InlineData(10, 5, true, true, 3)]
    public void ForgeVisual_LevelBand_MapsToExpectedStyle(byte level, byte band, bool sheen, bool sweep, byte sparkles)
    {
        EnhancementTierStyle style = EnhancementTierStyles.Get(level);

        style.Tier.Should().Be(band);
        (style.SheenAmount > 0f).Should().Be(sheen, "+1..+3 only light the edges; from +4 the metal itself changes colour");
        style.HasSweep.Should().Be(sweep, "a light sweep crosses the item from +7");
        style.Sparkles.Should().Be(sparkles, "only +10 sparkles");
        if (level > 0)
        {
            style.EdgeAmount.Should().BeGreaterThan(0f, "every forged item gets a brighter edge");
            style.Tint.IsNone.Should().BeFalse("forge changes the item itself");
        }
    }

    [Fact]
    public void ForgeVisual_BandHues_AreSteelBlueVioletAmberGold()
    {
        static bool Bluish(ColorRgba c) => c.B > c.R && c.B > c.G;
        Bluish(EnhancementTierStyles.Get(5).Sheen).Should().BeTrue("+4..+6 is a cool steel-blue sheen");
        ColorRgba violet = EnhancementTierStyles.Get(7).Sheen;
        (violet.B > violet.G && violet.R > violet.G).Should().BeTrue("+7..+8 is violet");
        ColorRgba amber = EnhancementTierStyles.Get(9).Sheen;
        ColorRgba gold = EnhancementTierStyles.Get(10).Sheen;
        (amber.R > amber.G && amber.G > amber.B).Should().BeTrue("+9 is amber");
        (gold.R > gold.B && gold.G > amber.G).Should().BeTrue("+10 is a brighter, yellower gold than +9");
        EnhancementTierStyles.All.ToArray().Select(t => t.Accent).Distinct().Should().HaveCount(EnhancementTierStyles.All.Length);
    }

    [Fact]
    public void ForgeVisual_Sweep_RunsPeriodicallyAndLightsTheItemAlongItsPath()
    {
        EnhancementTierStyle radiant = EnhancementTierStyles.Get(10);
        ItemLightSweep mid = ForgeSheen.GetSweep(in radiant, radiant.SweepPeriod * 0.25f);
        mid.IsActive.Should().BeTrue();
        ItemLightSweep pause = ForgeSheen.GetSweep(in radiant, radiant.SweepPeriod * 0.8f);
        pause.IsActive.Should().BeFalse("the sweep pauses between passes");
        ForgeSheen.GetSweep(in radiant, radiant.SweepPeriod * 1.25f).Position.Should().BeApproximately(mid.Position, 1e-3f, "the sweep repeats every period");
        ForgeSheen.GetSweep(EnhancementTierStyles.Get(5), 0.3f).IsActive.Should().BeFalse("no sweep below +7");

        ItemLightSweep start = new(0.1f, 0.7f, 7f);
        ItemLightSweep end = new(0.9f, 0.7f, 7f);
        Vector2 bottomLeft = new(-8f, 8f);
        Vector2 topRight = new(8f, -8f);
        start.LiftAt(bottomLeft).Should().BeGreaterThan(start.LiftAt(topRight), "the band starts bottom-left");
        end.LiftAt(topRight).Should().BeGreaterThan(end.LiftAt(bottomLeft), "and ends top-right");
    }

    [Fact]
    public void ForgeVisual_Tint_RecoloursMetalMoreThanColouredParts()
    {
        ItemArtTint gold = EnhancementTierStyles.Get(10).Tint;
        ColorRgba steel = gold.ApplyFill(new ColorRgba(200, 205, 210, 255));
        ColorRgba wood = gold.ApplyFill(new ColorRgba(120, 70, 30, 255));
        (steel.R - steel.B).Should().BeGreaterThan(40, "grey metal turns gold");
        wood.R.Should().BeGreaterThan(wood.B, "a wooden grip stays warm");
        ItemArtTint.None.ApplyFill(new ColorRgba(1, 2, 3, 4)).Should().Be(new ColorRgba(1, 2, 3, 4));
        ItemArtTint.Silhouette(new ColorRgba(10, 20, 30, 128)).ApplyFill(new ColorRgba(200, 200, 200, 255))
            .Should().Be(new ColorRgba(10, 20, 30, 128), "the aura paints the silhouette one colour");
    }

    [Fact]
    public void EnchantAura_Category_MapsToColour()
    {
        EnchantAuraStyles.GetColour(EnchantAuraKind.Offense, 0f).Should().Be(EnchantAuraStyles.Crimson);
        EnchantAuraStyles.GetColour(EnchantAuraKind.Defense, 3f).Should().Be(EnchantAuraStyles.Azure);
        EnchantAuraStyles.GetColour(EnchantAuraKind.Utility, 7f).Should().Be(EnchantAuraStyles.Emerald);
        EnchantAuraStyles.GetColour(EnchantAuraKind.None, 0f).A.Should().Be(0);
        ColorRgba c = EnchantAuraStyles.Crimson;
        (c.R > c.G && c.R > c.B).Should().BeTrue("offense is crimson");
        c = EnchantAuraStyles.Azure;
        (c.B > c.R && c.B > c.G).Should().BeTrue("defense is azure");
        c = EnchantAuraStyles.Emerald;
        (c.G > c.R && c.G > c.B).Should().BeTrue("utility is emerald");

        float third = EnchantAuraStyles.MixedCycleSeconds / 3f;
        EnchantAuraStyles.GetColour(EnchantAuraKind.Mixed, 0f).Should().Be(EnchantAuraStyles.Crimson, "mixed shifts through all three");
        EnchantAuraStyles.GetColour(EnchantAuraKind.Mixed, third).Should().Be(EnchantAuraStyles.Azure);
        EnchantAuraStyles.GetColour(EnchantAuraKind.Mixed, 2f * third).Should().Be(EnchantAuraStyles.Emerald);
    }

    [Fact]
    public void EnchantAura_LineCount_ScalesMotes()
    {
        int[] motes = [.. Enumerable.Range(0, 5).Select(EnchantAuraStyles.GetMoteCount)];
        motes[0].Should().Be(0, "no lines, no aura");
        for (int lines = 1; lines <= 4; lines++)
        {
            motes[lines].Should().BeGreaterThan(motes[lines - 1], "every extra line adds motes");
            EnchantAuraStyles.GetIntensity(lines).Should().BeGreaterThan(EnchantAuraStyles.GetIntensity(lines - 1), "and a stronger outline");
        }

        EnchantAuraStyles.GetMoteCount(9).Should().Be(motes[4], "line counts clamp");
    }

    [Fact]
    public void EnchantGlow_DominantCategory_PacksIntoTheReplicatedByte()
    {
        EnchantmentCatalog catalog = s_rules.Enchantments;
        byte Of(EnchantCategory category, int skip) => catalog.All.ToArray().Where(d => d.Category == category).Skip(skip).First().Id;
        ItemEnchantments lines = default;
        _ = lines.TryAppend(new EnchantLine(Of(EnchantCategory.Offense, 0), 1), out lines);
        catalog.GetGlow(lines).Should().Be(new EnchantGlow(1, EnchantAuraKind.Offense));
        _ = lines.TryAppend(new EnchantLine(Of(EnchantCategory.Defense, 0), 2), out lines);
        catalog.GetGlow(lines).Kind.Should().Be(EnchantAuraKind.Mixed, "a tie between categories is mixed");
        _ = lines.TryAppend(new EnchantLine(Of(EnchantCategory.Defense, 1), 1), out lines);
        catalog.GetGlow(lines).Should().Be(new EnchantGlow(3, EnchantAuraKind.Defense), "the category with the most lines leads");
        catalog.GetGlow(default).Should().Be(EnchantGlow.None);

        for (byte n = 0; n <= 4; n++)
        {
            foreach (EnchantAuraKind kind in new[] { EnchantAuraKind.Offense, EnchantAuraKind.Defense, EnchantAuraKind.Utility, EnchantAuraKind.Mixed })
            {
                EnchantGlow glow = n == 0 ? EnchantGlow.None : new EnchantGlow(n, kind);
                EnchantGlow.Unpack(glow.Pack()).Should().Be(glow);
            }
        }

        EnchantGlow.Unpack(3).Should().Be(new EnchantGlow(3, EnchantAuraKind.Mixed), "a bare line count reads as a mixed aura");
    }

    [Fact]
    public void GearEffects_PerFrameMath_AllocatesNothing()
    {
        ItemEnchantments lines = default;
        _ = lines.TryAppend(new EnchantLine(s_rules.Enchantments.All[0].Id, 2), out lines);
        EnhancementTierStyle radiant = EnhancementTierStyles.Get(10);
        float sink = 0f;
        AllocationResult window = AllocationProbe.Measure(2000, warmupIterations: 2000, i =>
        {
            float t = i * 0.016f;
            EnchantGlow glow = EnchantGlow.Unpack(s_rules.Enchantments.GetGlow(lines).Pack());
            ColorRgba aura = EnchantAuraStyles.GetColour(EnchantAuraKind.Mixed, t);
            ItemLightSweep sweep = ForgeSheen.GetSweep(in radiant, t);
            ItemArtTint tint = EnhancementTierStyles.Get((byte)(i % 11)).Tint.WithBrighten(sweep.LiftAt(new Vector2(1f, -1f)));
            sink += tint.ApplyFill(aura).R + tint.ApplyOutline(aura).G + EnchantAuraStyles.GetMoteCount(glow.Lines);
        });

        window.Bytes.Should().Be(0, $"icons and held weapons run this every frame ({window})");
        sink.Should().BeGreaterThan(0f);
    }

    [Fact]
    public void GearEffects_WornArmourPerFrameMath_AllocatesNothing()
    {
        // The rig's worn-armour path, as WorldActorRenderer runs it each frame: per-slot forge level and packed glow for
        // all four armour slots, then per-piece forge tint, sheen sweep and aura outline, and the strongest glow for the
        // body motes. Probed across every forge level (+0..+10) and every enchant line count (0-4).
        EnchantmentCatalog enchants = s_rules.Enchantments;
        ItemEnchantments[] byLines = new ItemEnchantments[ItemEnchantments.MaxLines + 1];
        for (int n = 1; n < byLines.Length; n++)
        {
            byLines[n - 1].TryAppend(new EnchantLine(enchants.All[n - 1].Id, 1), out byLines[n]).Should().BeTrue();
        }

        int[] armourSlots = [PlayerInventoryLayout.HeadSlot, PlayerInventoryLayout.ChestSlot, PlayerInventoryLayout.LegsSlot, PlayerInventoryLayout.FeetSlot];
        ItemSlot[] slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        float sink = 0f;
        int maxLines = 0;
        AllocationResult window = AllocationProbe.Measure(2000, warmupIterations: 2000, i =>
        {
            float t = i * 0.016f;
            for (int s = 0; s < armourSlots.Length; s++)
            {
                // Each slot walks its own (level, lines) cycle, so 2000 frames cover all 11 x 5 combinations in every slot.
                int combo = (i + (s * 7)) % 55;
                slots[armourSlots[s]] = new ItemSlot(1, 1, UpgradeLevel: (byte)(combo % 11), Enchantments: byLines[combo / 11]);
            }

            ReadOnlySpan<ItemSlot> view = slots;
            ArmorVfx fx = new(
                WorldActorRenderer.ArmorLevel(view, PlayerInventoryLayout.HeadSlot),
                WorldActorRenderer.ArmorGlow(enchants, view, PlayerInventoryLayout.HeadSlot),
                WorldActorRenderer.ArmorLevel(view, PlayerInventoryLayout.ChestSlot),
                WorldActorRenderer.ArmorGlow(enchants, view, PlayerInventoryLayout.ChestSlot),
                WorldActorRenderer.ArmorLevel(view, PlayerInventoryLayout.LegsSlot),
                WorldActorRenderer.ArmorGlow(enchants, view, PlayerInventoryLayout.LegsSlot),
                WorldActorRenderer.ArmorLevel(view, PlayerInventoryLayout.FeetSlot),
                WorldActorRenderer.ArmorGlow(enchants, view, PlayerInventoryLayout.FeetSlot));
            sink += Piece(fx.HeadLevel, fx.HeadGlow, t) + Piece(fx.ChestLevel, fx.ChestGlow, t)
                + Piece(fx.LegsLevel, fx.LegsGlow, t) + Piece(fx.FeetLevel, fx.FeetGlow, t);
            EnchantGlow strongest = fx.Strongest;
            maxLines = Math.Max(maxLines, strongest.Lines);
            sink += EnchantAuraStyles.GetColour(strongest.Kind, t).B + EnchantAuraStyles.GetMoteCount(strongest.Lines);
        });

        window.Bytes.Should().Be(0, $"worn armour runs this every frame for each of the four pieces ({window})");
        sink.Should().BeGreaterThan(0f);
        maxLines.Should().Be(ItemEnchantments.MaxLines, "the probe reaches a fully enchanted piece");
        ArmorFinish.AuraLight(enchants.GetGlow(byLines[3]).Pack(), 0f).A
            .Should().BeGreaterThan(0, "an enchanted piece carries its aura colour on the lit edge");
        ArmorFinish.AuraLight(0, 0f).A.Should().Be(0, "a plain piece has no aura");
        ArmorFinish.PieceOutline(0f).Should().Be(RigSpace.Outline, "forge and enchant colours never replace the outline");

        static float Piece(byte level, byte glow, float t)
        {
            ItemLightSweep sweep = ForgeSheen.GetSweep(EnhancementTierStyles.Get(level), t);
            ColorRgba body = ArmorFinish.PieceTint(level).WithBrighten(sweep.LiftAt(new Vector2(0f, -14f))).ApplyFill(new ColorRgba(180, 190, 200, 255));
            ColorRgba edge = ArmorFinish.AuraLight(glow, t);
            return body.R + edge.B + ArmorFinish.PieceOutline(0f).B;
        }
    }
}
