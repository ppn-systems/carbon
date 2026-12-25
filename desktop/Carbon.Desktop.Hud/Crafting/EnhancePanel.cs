// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Maps.Building.Structures;
using static Carbon.Desktop.Hud.Crafting.EnhanceLayout;
using static Carbon.Desktop.Hud.Crafting.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The enhance tab of the forge window (ADR-024): the stage with the anvil, the level step, the odds, the materials, the
/// protection scrolls and the forge button. The server rolls; the odds shown come from the synced tables.
/// </summary>
internal sealed class EnhancePanel
{
    private const float ItemSize = 48f;

    private readonly ForgeEnhancementVfx _vfx;
    private readonly ForgeOddsBar _oddsBar = new();
    private readonly CachedText _name = new();
    private readonly CachedLabel<int> _levelNow = new();
    private readonly CachedLabel<int> _levelNext = new();
    private readonly CachedLabel<int> _powerNow = new();
    private readonly CachedLabel<int> _powerNext = new();
    private readonly CachedText _durability = new();
    private readonly CachedText _outcome = new();
    private readonly CachedText _button = new();
    private readonly CachedText _maxLevel = new();
    private readonly CachedLabel<(int Have, int Need)>[] _counts = CachedLabel<(int Have, int Need)>.Rows(MaxMaterialRows);
    private readonly CachedText[] _scrollChoices = CachedText.CreateArray(4);
    private int _protectionChoice = -1;
    private uint _lastItemId;

    public EnhancePanel(ForgeEnhancementVfx vfx) => _vfx = vfx;

    /// <summary>Gets the upgrade the forge would work on <paramref name="item"/>, when it can take one.</summary>
    internal static EnhancementStep? NextStep(ItemRules rules, in ItemSlot item) =>
        ItemEnhancementPolicy.TryGetStep(rules, in item, out EnhancementStep? step) ? step : null;

    /// <summary>Gets whether protection chip <paramref name="index"/> (-1: no scroll) can be picked for a risky step.</summary>
    internal static bool CanPickProtection(EnhancementTable table, EnhancementStep step, ReadOnlySpan<ItemSlot> slots, int index) =>
        index < 0 || (table.Protections[index].AppliesTo(step) && InventoryContainer.CountItem(slots, table.Protections[index].ItemId) > 0);

    /// <summary>Returns the odds the server rolls for <paramref name="step"/>: with the picked scroll, when it applies and is carried.</summary>
    internal (int Success, int NoChange, int Downgrade, int Destroy) Odds(EnhancementTable table, EnhancementStep step, ReadOnlySpan<ItemSlot> slots) =>
        EnhancementTable.GetOdds(step, this.PickedScroll(table, step) is { } scroll && InventoryContainer.CountItem(slots, scroll.ItemId) > 0 ? scroll : null);

    /// <summary>Gets whether the picked scroll applies to <paramref name="step"/> and none is carried.</summary>
    internal bool IsScrollMissing(EnhancementTable table, EnhancementStep step, ReadOnlySpan<ItemSlot> slots) =>
        this.PickedScroll(table, step) is { } scroll && InventoryContainer.CountItem(slots, scroll.ItemId) <= 0;

    /// <summary>Gets whether the forge button is drawn enabled.</summary>
    internal bool CanForge(EnhancementTable table, IWorldEconomyView economy, ReadOnlySpan<ItemSlot> slots, EnhancementStep? step) =>
        !_vfx.IsActive && step is not null &&
        ItemEnhancementPolicy.CheckStock(slots, step, this.PickedScroll(table, step)?.ItemId ?? 0U) == EnhancementStock.Ok &&
        economy.LocalPlayerGold >= step.Gold && economy.IsNearForgeStation();

    /// <summary>Gets the text key of why the forge cannot start, or <see langword="null"/> when it can or is busy.</summary>
    internal string? Reason(EnhancementTable table, IWorldEconomyView economy, ReadOnlySpan<ItemSlot> slots, EnhancementStep? step)
    {
        if (_vfx.IsActive || step is null)
        {
            return null;
        }

        return !economy.IsNearForgeStation() ? "forge.station_missing"
            : this.IsScrollMissing(table, step, slots) ? "forge.no_scroll"
            : ItemEnhancementPolicy.CheckStock(slots, step, this.PickedScroll(table, step)?.ItemId ?? 0U) != EnhancementStock.Ok ? "forge.missing_materials"
            : economy.LocalPlayerGold < step.Gold ? "forge.not_enough_gold"
            : null;
    }

    /// <summary>Gives the protection scroll the next attempt spends (0: none); false when the one picked is not carried.</summary>
    public bool TryResolveProtection(ItemRules rules, ReadOnlySpan<ItemSlot> slots, in ItemSlot item, out ushort scrollItemId)
    {
        ArgumentNullException.ThrowIfNull(rules);
        scrollItemId = 0;
        if (!ItemEnhancementPolicy.TryGetStep(rules, in item, out EnhancementStep? step) || this.PickedScroll(rules.Enhancement, step) is not { } scroll)
        {
            return true;
        }

        if (InventoryContainer.CountItem(slots, scroll.ItemId) <= 0)
        {
            return false;
        }

        scrollItemId = (ushort)scroll.ItemId;
        return true;
    }

    /// <summary>Picks the protection chip under <paramref name="mouse"/>.</summary>
    public bool HandleClick(Vector2 mouse, float ox, float oy, EnhancementTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        for (int i = -1; i < table.Protections.Length; i++)
        {
            if (GetProtectionRect(ox, oy, i, table.Protections.Length).Contains(mouse))
            {
                _protectionChoice = i;
                return true;
            }
        }

        return false;
    }

    public void CollectFocus(HudFocusTargets targets, IWorldReadModel world, ReadOnlySpan<ItemSlot> slots, in ItemSlot item, float ox, float oy)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(world);
        EnhancementTable table = world.Items.Rules.Enhancement;
        EnhancementStep? step = NextStep(world.Items.Rules, in item);
        if (step is { IsRisky: true })
        {
            for (int i = -1; i < table.Protections.Length; i++)
            {
                if (CanPickProtection(table, step, slots, i))
                {
                    targets.Add(GetProtectionRect(ox, oy, i, table.Protections.Length));
                }
            }
        }

        if (this.CanForge(table, world, slots, step))
        {
            targets.Add(GetForgeButtonRect(ox, oy));
        }
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        ReadOnlySpan<ItemSlot> slots,
        in ItemSlot item,
        float ox,
        float oy,
        Vector2? mouse,
        bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        UiSurface.DrawCard(spriteBatch, skin, GetStageRect(ox, oy));
        if (!ItemEnhancementPolicy.TryGetStep(inventory.Items.Rules, in item, out EnhancementStep? step))
        {
            return;
        }

        EnhancementTable table = inventory.Items.Rules.Enhancement;
        (int, int, int, int) odds = this.Odds(table, step, slots);
        ForgeOddsBar.Draw(spriteBatch, skin, GetOddsBarRect(ox, oy), in odds);
        ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
        for (int i = 0; i < materials.Length && i < MaxMaterialRows; i++)
        {
            RectangleF row = GetMaterialRect(ox, oy, i);
            ItemRow.Draw(spriteBatch, skin, in row, ItemCellState.OfStack(inventory.Items.Rules, materials[i].ItemId), mouse is { } over && row.Contains(over), chosen: false);
        }

        if (step.IsRisky)
        {
            for (int i = -1; i < table.Protections.Length; i++)
            {
                RectangleF chip = GetProtectionRect(ox, oy, i, table.Protections.Length);
                bool can = CanPickProtection(table, step, slots, i);
                UiChip.Draw(spriteBatch, skin, in chip, on: i == _protectionChoice, hover: can && mouse is { } over && chip.Contains(over));
            }
        }

        RectangleF button = GetForgeButtonRect(ox, oy);
        UiButton.Draw(spriteBatch, skin, in button, UiButtonKind.Primary, UiButton.Resolve(in button, mouse, pointerDown, this.CanForge(table, economy, slots, step)));
    }

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldInventoryView world,
        IVectorArtLibrary? art,
        in ItemSlot item,
        float ox,
        float oy,
        float time,
        GraphicsQuality quality)
    {
        ArgumentNullException.ThrowIfNull(world);
        RectangleF stage = GetStageRect(ox, oy);
        Vector2 itemCenter = new(stage.X + (stage.Width * 0.5f), stage.Y + 52f);
        if (!_vfx.IsActive && !item.IsEmpty)
        {
            _lastItemId = item.ItemId;
        }

        uint shown = _vfx.IsActive && _lastItemId != 0U ? _lastItemId : item.ItemId;
        CompiledItemVectorArt? itemArt = null;
        _ = shown != 0U && art is not null && art.TryGetItem(shown, out itemArt);
        DrawAnvil(batch, art, new Vector2(itemCenter.X, stage.Bottom - 34f));
        _vfx.DrawBehind(batch, itemCenter, stage);
        if (itemArt is not null && !_vfx.HidesItem)
        {
            GearIcon.Draw(
                batch,
                itemArt,
                itemCenter + _vfx.GetItemOffset(),
                ItemSize,
                ItemEnhancementPolicy.GetUpgradeLevel(in item),
                world.Items.Rules.Enchantments.GetGlow(item.Enchantments),
                time,
                quality);
        }

        _vfx.DrawFront(batch, itemCenter, itemArt?.AccentColor ?? UiPalette.TextMuted);
        if (!ItemEnhancementPolicy.TryGetStep(world.Items.Rules, in item, out EnhancementStep? step))
        {
            return;
        }

        ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
        for (int i = 0; i < materials.Length && i < MaxMaterialRows; i++)
        {
            ItemRow.DrawIcon(batch, art, GetMaterialRect(ox, oy, i), ItemCellState.OfStack(world.Items.Rules, materials[i].ItemId), time, quality);
        }

        EnhancementTable table = world.Items.Rules.Enhancement;
        for (int i = 0; step.IsRisky && art is not null && i < table.Protections.Length; i++)
        {
            RectangleF chip = GetProtectionRect(ox, oy, i, table.Protections.Length);
            if (art.TryGetItem(table.Protections[i].ItemId, out CompiledItemVectorArt? scroll))
            {
                GearIcon.Draw(batch, scroll, new Vector2(chip.X + MathF.Floor(chip.Width * 0.5f) - 14f, chip.Y + (chip.Height * 0.5f)), 18f, 0, default, time, quality);
            }
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        ReadOnlySpan<ItemSlot> slots,
        in ItemSlot item,
        float ox,
        float oy,
        Vector2? mouse,
        bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(economy);
        BitmapFont font = fonts.Ui;
        this.DrawOutcome(spriteBatch, font, economy, item.IsEmpty ? (byte)0 : ItemEnhancementPolicy.GetUpgradeLevel(in item), ox, oy);
        if (item.IsEmpty)
        {
            _ = TwoLineText.Draw(spriteBatch, font, GameText.Get("forge.no_gear"), InfoRect(ox, oy, 0f, 40f), UiPalette.TextMuted, scale: UiMetrics.BodyScale);
            return;
        }

        ItemRules rules = inventory.Items.Rules;
        byte level = ItemEnhancementPolicy.GetUpgradeLevel(in item);
        string name = inventory.Items.GetDisplayName(item.ItemId);
        if (level > 0)
        {
            name = _name.Format("inventory.enhanced_name", new TextArg("name", name), new TextArg("level", level));
        }

        _ = TwoLineText.Draw(spriteBatch, font, name, InfoRect(ox, oy, 0f, 40f), UiPalette.TextPrimary, scale: UiMetrics.BodyScale);
        if (!ItemEnhancementPolicy.TryGetStep(rules, in item, out EnhancementStep? step))
        {
            _ = TwoLineText.Draw(
                spriteBatch,
                font,
                _maxLevel.Format("forge.max_level", new TextArg("level", rules.Enhancement.MaxLevel)),
                InfoRect(ox, oy, 46f, 40f),
                UiPalette.TextWarm,
                scale: UiMetrics.BodyScale);
            return;
        }

        this.DrawStep(spriteBatch, skin, font, rules, item.ItemId, level, ox, oy);
        (int Success, int NoChange, int Downgrade, int Destroy) odds = this.Odds(rules.Enhancement, step, slots);
        string risk = GameText.Get(odds.Destroy > 0 ? "forge.risk.break" : odds.Downgrade > 0 ? "forge.risk.drop" : "forge.risk.safe");
        ColorRgba riskColor = odds.Destroy > 0 ? ForgeOutcomeStyle.Destroy : odds.Downgrade > 0 ? ForgeOutcomeStyle.Downgrade : ForgeOutcomeStyle.Success;
        _ = TwoLineText.Draw(spriteBatch, font, risk, InfoRect(ox, oy, 90f, 30f), riskColor);
        _oddsBar.DrawText(spriteBatch, font, ox, oy, in odds);
        this.DrawMaterials(spriteBatch, skin, font, inventory, slots, step, ox, oy);
        this.DrawChoices(spriteBatch, font, rules.Enhancement, slots, step, ox, oy);
        this.DrawFoot(spriteBatch, skin, font, rules, economy, slots, step, level, ox, oy, mouse, pointerDown);
    }

    /// <summary>Gets the material or protection scroll under <paramref name="mouse"/>, for its card.</summary>
    public bool TryGetHovered(Vector2 mouse, ItemRules rules, in ItemSlot item, float ox, float oy, out uint itemId, out RectangleF anchor)
    {
        ArgumentNullException.ThrowIfNull(rules);
        itemId = 0U;
        anchor = default;
        if (!ItemEnhancementPolicy.TryGetStep(rules, in item, out EnhancementStep? step))
        {
            return false;
        }

        ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
        for (int i = 0; i < materials.Length && i < MaxMaterialRows; i++)
        {
            anchor = GetMaterialRect(ox, oy, i);
            if (anchor.Contains(mouse))
            {
                itemId = materials[i].ItemId;
                return true;
            }
        }

        ReadOnlySpan<EnhancementProtection> protections = rules.Enhancement.Protections;
        for (int i = 0; step.IsRisky && i < protections.Length; i++)
        {
            anchor = GetProtectionRect(ox, oy, i, protections.Length);
            if (anchor.Contains(mouse))
            {
                itemId = protections[i].ItemId;
                return true;
            }
        }

        return false;
    }

    private static RectangleF InfoRect(float ox, float oy, float top, float height) =>
        new(ox + InfoX, GetStageRect(ox, oy).Y + top, InfoWidth, height);

    private static void DrawAnvil(GeometryBatch batch, IVectorArtLibrary? art, Vector2 center)
    {
        if (art is null || !art.TryGetStructure((byte)StructureKind.ForgeAnvil, out CompiledStructureArt? anvil))
        {
            return;
        }

        const float Scale = 2f;
        Vector2 origin = center - new Vector2(16f * Scale, 16f * Scale);
        BonePose pose = BonePose.Identity;
        CompiledVectorShape[] shapes = anvil.Shapes;
        for (int i = 0; i < shapes.Length; i++)
        {
            RigShapePainter.DrawShapeAt(batch, in shapes[i], in pose, origin, Scale, Scale, hitFlash: 0f, alpha: 255);
        }
    }

    private EnhancementProtection? PickedScroll(EnhancementTable table, EnhancementStep step) =>
        _protectionChoice >= 0 && _protectionChoice < table.Protections.Length && table.Protections[_protectionChoice].AppliesTo(step)
            ? table.Protections[_protectionChoice]
            : null;

    // "+8 -> +9" with a pixel arrow, and under it what the step is worth.
    private void DrawStep(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, ItemRules rules, uint itemId, byte level, float ox, float oy)
    {
        float y = GetStageRect(ox, oy).Y + 44f;
        this.DrawArrowed(spriteBatch, skin, font, _levelNow.Get(level, static l => $"+{l}"), _levelNext.Get(level + 1, static l => $"+{l}"), ox + InfoX, y, UiMetrics.TitleScale, UiPalette.TextWarm);
        if (ItemEnhancementPolicy.TryGetWearOnly(rules, itemId, out ItemArchetype? gear) && gear is not null)
        {
            string wear = _durability.Format(
                "forge.durability_step",
                new TextArg("now", (long)MathF.Round(ItemEnhancementPolicy.GetEffectiveMaxDurability(rules, gear, level))),
                new TextArg("next", (long)MathF.Round(ItemEnhancementPolicy.GetEffectiveMaxDurability(rules, gear, (byte)(level + 1)))));
            _ = TwoLineText.Draw(spriteBatch, font, wear, InfoRect(ox, oy, 68f, 30f), UiPalette.TextMuted);
            return;
        }

        int now = (int)(ItemEnhancementPolicy.GetStatMultiplier(rules, level) * 100);
        int next = (int)(ItemEnhancementPolicy.GetStatMultiplier(rules, (byte)(level + 1)) * 100);
        this.DrawArrowed(spriteBatch, skin, font, _powerNow.Get(now, static p => $"{p}%"), _powerNext.Get(next, static p => $"{p}%"), ox + InfoX, y + 24f, UiMetrics.BodyScale, UiPalette.TextMuted);
    }

    private void DrawArrowed(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, string from, string to, float x, float y, float scale, ColorRgba color)
    {
        spriteBatch.DrawOutlinedString(font, from, new Vector2(x, y), color, UiPalette.TextOutline, 1, scale);
        float side = UiPixelGlyphs.Side(skin.PixelScale);
        float arrow = x + font.MeasureString(from, TextLayoutOptions.Default, scale).Width + UiMetrics.Space1;
        UiPixelGlyphs.Draw(
            spriteBatch,
            skin,
            UiPixelGlyph.ArrowRight,
            new Vector2(MathF.Floor(arrow + (side * 0.5f)), MathF.Floor(y + (font.LineHeight * scale * 0.5f))),
            UiPalette.TextMuted);
        spriteBatch.DrawOutlinedString(font, to, new Vector2(MathF.Floor(arrow + side + UiMetrics.Space1), y), color, UiPalette.TextOutline, 1, scale);
    }

    private void DrawMaterials(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, IWorldInventoryView inventory, ReadOnlySpan<ItemSlot> slots, EnhancementStep step, float ox, float oy)
    {
        uint scrollItemId = this.PickedScroll(inventory.Items.Rules.Enhancement, step)?.ItemId ?? 0U;
        ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
        for (int i = 0; i < materials.Length && i < MaxMaterialRows; i++)
        {
            int have = InventoryContainer.CountItem(slots, materials[i].ItemId);
            int need = ItemEnhancementPolicy.NeededQuantity(materials[i], scrollItemId);
            MaterialRow.DrawText(
                spriteBatch,
                skin,
                font,
                GetMaterialRect(ox, oy, i),
                inventory.Items.GetDisplayName(materials[i].ItemId),
                _counts[i].Get((have, need), static k => $"{k.Have}/{k.Need}"),
                have >= need);
        }
    }

    // The "no scroll" chip plus one per protection scroll, each with the count carried.
    private void DrawChoices(SpriteBatch spriteBatch, BitmapFont font, EnhancementTable table, ReadOnlySpan<ItemSlot> slots, EnhancementStep step, float ox, float oy)
    {
        for (int i = -1; step.IsRisky && i < table.Protections.Length; i++)
        {
            RectangleF chip = GetProtectionRect(ox, oy, i, table.Protections.Length);
            string label = i < 0
                ? GameText.Get("forge.scroll.none")
                : _scrollChoices[i].Format("forge.scroll.choice", new TextArg("count", InventoryContainer.CountItem(slots, table.Protections[i].ItemId)));
            // The scroll's picture and its count stand together in the middle of the chip.
            float half = MathF.Floor(chip.Width * 0.5f);
            RectangleF text = i < 0 ? chip : new RectangleF(chip.X + half - 4f, chip.Y, 32f, chip.Height);
            ColorRgba color = !CanPickProtection(table, step, slots, i) ? UiPalette.TextDisabled
                : i == _protectionChoice ? UiPalette.TextPrimary
                : UiPalette.TextMuted;
            NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, label, in text, text.Width - UiMetrics.Space1, color, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }
    }

    private void DrawFoot(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        ItemRules rules,
        IWorldEconomyView economy,
        ReadOnlySpan<ItemSlot> slots,
        EnhancementStep step,
        byte level,
        float ox,
        float oy,
        Vector2? mouse,
        bool pointerDown)
    {
        RectangleF fee = GetFeeRect(ox, oy);
        bool affordable = economy.LocalPlayerGold >= step.Gold;
        Vector2 at = new(MathF.Floor(fee.Right - MoneyText.Measure(skin, font, step.Gold)), fee.Y + (fee.Height * 0.5f));
        MoneyText.DrawSign(spriteBatch, skin, at, diamond: false, affordable);
        MoneyText.DrawText(spriteBatch, skin, font, step.Gold, at, diamond: false, affordable);
        if (this.Reason(rules.Enhancement, economy, slots, step) is { } reason)
        {
            _ = TwoLineText.Draw(spriteBatch, font, GameText.Get(reason), GetReasonRect(ox, oy), UiPalette.DangerText, centered: true);
        }

        RectangleF button = GetForgeButtonRect(ox, oy);
        string action = _vfx.IsActive && _vfx.PlayingOutcome == EnhancementOutcome.None
            ? GameText.Get("forge.forging")
            : _button.Format("forge.button", new TextArg("level", level + 1));
        UiButtonState state = _vfx.IsActive
            ? UiButtonState.Normal
            : UiButton.Resolve(in button, mouse, pointerDown, this.CanForge(rules.Enhancement, economy, slots, step));
        UiButton.DrawLabel(spriteBatch, font, action, in button, state);
    }

    // The caption of the outcome being played or just received, under the stage's notes.
    private void DrawOutcome(SpriteBatch spriteBatch, BitmapFont font, IWorldEconomyView economy, byte level, float ox, float oy)
    {
        EnhancementOutcome shown = _vfx.PlayingOutcome != EnhancementOutcome.None
            ? _vfx.PlayingOutcome
            : economy.ForgeFeedbackTimer > 0f && !_vfx.IsActive ? economy.LastForgeOutcome : EnhancementOutcome.None;
        if (shown == EnhancementOutcome.None)
        {
            return;
        }

        byte shownLevel = economy.LastForgeNewLevel;
        if (_vfx.IsPreview)
        {
            // A preview has no server result: label it with the level the chosen item would reach.
            shownLevel = shown switch
            {
                EnhancementOutcome.Success => (byte)(level + 1),
                EnhancementOutcome.Downgrade => (byte)Math.Max(0, level - 1),
                EnhancementOutcome.NoChange or EnhancementOutcome.Destroyed or EnhancementOutcome.None => level,
                _ => level,
            };
        }

        _ = TwoLineText.Draw(
            spriteBatch,
            font,
            ForgeOutcomeStyle.DescribeOutcome(_outcome, shown, shownLevel),
            InfoRect(ox, oy, 120f, 30f),
            ForgeOutcomeStyle.OutcomeTextColor(shown));
    }
}
