// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// Top-overlay confirmation dialog for Potential (<c>TN</c>) attribute respec inside the Character Info modal (ADR-081).
/// Previews the exact 100% <c>TN</c> refund, displays owned <c>marrow_cleansing_elixir</c> count and acquisition paths,
/// and dims the underlying sheet across three explicit render passes.
/// </summary>
internal sealed class RespecConfirmPopupWidget
{
    private static readonly ColorRgba s_scrimColor = new(6, 8, 14, 188);
    private static readonly ColorRgba s_refundText = new(120, 226, 150, 255);
    private static readonly ColorRgba s_missingText = new(244, 138, 138, 255);

    private readonly CachedLabel<(ulong RefundTn, int Version)> _refundLabel = new();
    private readonly CachedLabel<(int Count, int Version)> _costLabel = new();

    public bool IsOpen { get; private set; }

    public void Open() => this.IsOpen = true;

    public void Close() => this.IsOpen = false;

    public static bool HasAllocatedSteps(IWorldCombatView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        for (int i = 0; i < CharacterStatsPreview.Attributes.Length; i++)
        {
            if (world.GetAttributePoints(CharacterStatsPreview.Attributes[i]) > 0U)
            {
                return true;
            }
        }

        return false;
    }

    public static ulong ComputeRefundPotential(IWorldCombatView world, ProgressionConfig? cfg)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (cfg is null)
        {
            return 0UL;
        }

        UInt128 total = 0;
        for (int i = 0; i < CharacterStatsPreview.Attributes.Length; i++)
        {
            PrimaryAttributeId attr = CharacterStatsPreview.Attributes[i];
            uint steps = world.GetAttributePoints(attr);
            if (steps > 0U && cfg.Attributes.Get(attr) is not null)
            {
                total += cfg.GetAttributeCost(attr).ComputeBatchCost(0U, steps);
            }
        }

        return total >= ulong.MaxValue ? ulong.MaxValue : (ulong)total;
    }

    public static int CountBackpackElixirs(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        ItemCatalog? catalog = world.Items?.Current;
        if (catalog is null)
        {
            return 0;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        int total = 0;
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            ItemSlot slot = slots[i];
            if (!slot.IsEmpty &&
                slot.Quantity > 0 &&
                catalog.TryGet(slot.ItemId, out ItemCatalogEntry? entry) &&
                entry is { ResetsAttributes: true })
            {
                total += slot.Quantity;
            }
        }

        return total;
    }

    public bool TryHitTest(
        Vector2 mousePos,
        IWorldReadModel world,
        in PlayerModalLayout layout,
        out bool confirmed)
    {
        ArgumentNullException.ThrowIfNull(world);
        confirmed = false;
        if (!this.IsOpen)
        {
            return false;
        }

        if (!HasAllocatedSteps(world))
        {
            this.IsOpen = false;
            return true;
        }

        RectangleF popupRect = GetPopupRect(in layout);
        if (!popupRect.Contains(mousePos))
        {
            this.IsOpen = false;
            return true;
        }

        RectangleF cancelBtn = GetCancelButtonRect(in popupRect, layout.Scale);
        if (cancelBtn.Contains(mousePos))
        {
            this.IsOpen = false;
            return true;
        }

        RectangleF confirmBtn = GetConfirmButtonRect(in popupRect, layout.Scale);
        if (confirmBtn.Contains(mousePos))
        {
            bool canConfirm = world.IsLocalPlayerCreative || CountBackpackElixirs(world) > 0;
            if (canConfirm)
            {
                this.IsOpen = false;
                confirmed = true;
            }

            return true;
        }

        return true;
    }

    public void DrawOverlay(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        in Matrix4x4 screenProj,
        in PlayerModalLayout layout,
        IWorldReadModel world,
        Vector2? mouseScreenPos)
    {
        if (!this.IsOpen)
        {
            return;
        }

        if (!HasAllocatedSteps(world))
        {
            this.IsOpen = false;
            return;
        }

        float s = layout.Scale;
        float ts = layout.TextScale;
        ColorRgba black = UiPalette.TextOutline;
        RectangleF popupRect = GetPopupRect(in layout);
        RectangleF refundBox = GetRefundBoxRect(in popupRect, s);
        RectangleF confirmBtn = GetConfirmButtonRect(in popupRect, s);
        RectangleF cancelBtn = GetCancelButtonRect(in popupRect, s);

        int elixirCount = CountBackpackElixirs(world);
        bool isCreative = world.IsLocalPlayerCreative;
        bool canConfirm = isCreative || elixirCount > 0;
        bool hoverConfirm = canConfirm && mouseScreenPos.HasValue && confirmBtn.Contains(mouseScreenPos.Value);
        bool hoverCancel = mouseScreenPos.HasValue && cancelBtn.Contains(mouseScreenPos.Value);

        // Pass 1 (Geometry): dim the underlying sheet.
        geometryBatch.Begin(screenProj);
        geometryBatch.FillRectangle(new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH), s_scrimColor);
        geometryBatch.End();

        // Pass 2 (Skin): popup card, refund inset, and Confirm / Cancel buttons.
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        skin.DrawCard(spriteBatch, in popupRect, UiPalette.BorderActive, bodyAlpha: 255);
        skin.DrawInset(spriteBatch, in refundBox, UiPalette.SlotFill, UiPalette.ConfirmBorder);
        skin.DrawButton(
            spriteBatch,
            in confirmBtn,
            canConfirm ? (hoverConfirm ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill) : UiPalette.SlotFill,
            canConfirm ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
        skin.DrawButton(
            spriteBatch,
            in cancelBtn,
            hoverCancel ? UiPalette.SlotHoverFill : UiPalette.CardFill,
            hoverCancel ? UiPalette.DangerBorder : UiPalette.BorderOuter);
        spriteBatch.End();

        // Pass 3 (Text): title, exact +TN refund, cost & owned count, preservation note, source hint, and button labels.
        BitmapFont uiFont = fonts.Ui;
        BitmapFont numericFont = fonts.Numeric;
        BitmapFont captionFont = fonts.Caption;
        float padX = MathF.Round(14f * s);
        float innerW = popupRect.Width - (padX * 2f);
        ulong refundTn = ComputeRefundPotential(world, world.Progression?.Current);

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        spriteBatch.DrawOutlinedString(
            uiFont,
            GameText.Get("character.respec_title"),
            new Vector2(popupRect.X + padX, popupRect.Y + MathF.Round(12f * s)),
            UiPalette.TextWarm,
            black,
            1,
            layout.TitleScale);

        string refundStr = _refundLabel.Get(
            (refundTn, GameText.Current.Version),
            static k => GameText.Format("character.respec_refund", new TextArg("tn", PowerNumberFormatter.FormatExact(k.RefundTn))));
        NineSliceUiSkin.DrawCenteredTruncatedText(
            spriteBatch,
            numericFont,
            refundStr,
            in refundBox,
            refundBox.Width - MathF.Round(12f * s),
            s_refundText,
            black,
            ts);

        string costStr = isCreative
            ? GameText.Get("character.respec_cost_creative")
            : _costLabel.Get(
                (elixirCount, GameText.Current.Version),
                static k => GameText.Format("character.respec_cost_item", new TextArg("count", k.Count)));
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            uiFont,
            costStr.AsSpan(),
            new Vector2(popupRect.X + padX, popupRect.Y + MathF.Round(84f * s)),
            innerW,
            isCreative ? s_refundText : (elixirCount > 0 ? UiPalette.TextPrimary : s_missingText),
            black,
            ts);

        float captionScale = MathF.Max(1f, ts);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            captionFont,
            GameText.Get("character.respec_note").AsSpan(),
            new Vector2(popupRect.X + padX, popupRect.Y + MathF.Round(108f * s)),
            innerW,
            UiPalette.TextMuted,
            black,
            captionScale);

        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            captionFont,
            GameText.Get("character.respec_sources").AsSpan(),
            new Vector2(popupRect.X + padX, popupRect.Y + MathF.Round(126f * s)),
            innerW,
            !canConfirm ? UiPalette.TextWarm : UiPalette.TextMuted,
            black,
            captionScale);

        NineSliceUiSkin.DrawCenteredTruncatedText(
            spriteBatch,
            uiFont,
            GameText.Get("character.respec_confirm"),
            in confirmBtn,
            confirmBtn.Width - MathF.Round(10f * s),
            canConfirm ? UiPalette.TextPrimary : UiPalette.TextDisabled,
            black,
            ts);
        NineSliceUiSkin.DrawCenteredTruncatedText(
            spriteBatch,
            uiFont,
            GameText.Get("character.respec_cancel"),
            in cancelBtn,
            cancelBtn.Width - MathF.Round(10f * s),
            UiPalette.TextPrimary,
            black,
            ts);
        spriteBatch.End();
    }

    internal static RectangleF GetPopupRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float w = MathF.Min(layout.ContentW - MathF.Round(24f * s), MathF.Round(356f * s));
        float h = MathF.Round(192f * s);
        float x = layout.Ox + MathF.Round((layout.PanelW - w) * 0.5f);
        float y = layout.Oy + MathF.Round((layout.PanelH - h) * 0.5f);
        return new RectangleF(x, y, w, h);
    }

    internal static RectangleF GetRefundBoxRect(in RectangleF popupRect, float s)
    {
        float padX = MathF.Round(14f * s);
        return new RectangleF(
            popupRect.X + padX,
            popupRect.Y + MathF.Round(40f * s),
            popupRect.Width - (padX * 2f),
            MathF.Round(34f * s));
    }

    internal static RectangleF GetConfirmButtonRect(in RectangleF popupRect, float s)
    {
        float padX = MathF.Round(14f * s);
        float gap = MathF.Round(10f * s);
        float btnW = MathF.Floor((popupRect.Width - (padX * 2f) - gap) * 0.5f);
        float btnH = MathF.Round(28f * s);
        return new RectangleF(popupRect.X + padX, popupRect.Bottom - MathF.Round(12f * s) - btnH, btnW, btnH);
    }

    internal static RectangleF GetCancelButtonRect(in RectangleF popupRect, float s)
    {
        RectangleF confirm = GetConfirmButtonRect(in popupRect, s);
        float gap = MathF.Round(10f * s);
        return new RectangleF(confirm.Right + gap, confirm.Y, confirm.Width, confirm.Height);
    }
}
