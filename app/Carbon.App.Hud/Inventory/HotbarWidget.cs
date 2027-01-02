// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Input;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Build;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Hud.ItemCells.Cards;
using Carbon.App.Hud.Status.Vitals;
using Carbon.App.Rendering.Feedback;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.App.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Containers;

namespace Carbon.App.Hud.Inventory;

/// <summary>
/// Centered 9-slot (<c>1..9</c>) hotbar on the HUD plate and the composed vitals strip
/// (<see cref="VitalsClusterWidget"/>), delegating the hovered slot's card to <see cref="ItemCardPopup"/> and the slots'
/// answers to <see cref="SlotReactions"/>.
/// </summary>
internal sealed class HotbarWidget
{
    private const int SlotCount = SlotReactions.HotbarSlots;
    internal const float SlotSize = 54f;

    /// <summary>Item icon size in a hotbar slot: icons cover at least 65% of the slot edge.</summary>
    internal const float IconSize = 42f;

    /// <summary>Icon centre height as a share of the slot edge.</summary>
    internal const float IconCenterShare = 0.44f;

    /// <summary>How far the selected slot stands above the others.</summary>
    internal const float SelectedLift = 5f;

    private const float Gap = 5f;
    private const float TotalWidth = (SlotCount * SlotSize) + ((SlotCount - 1) * Gap); // 526px
    private const float BottomMargin = 16f;
    private const float PlatePad = 7f;

    /// <summary>Rate of the selection ring's exponential slide toward the selected slot (per second).</summary>
    internal const float SelectionSlideRate = 22f;

    private static readonly ColorRgba s_emptyFill = new(255, 255, 255, 12);
    private static readonly ColorRgba s_emptyOutline = new(255, 255, 255, 32);
    private static readonly ColorRgba s_filledFill = new(255, 255, 255, 20);
    private static readonly ColorRgba s_emptyKey = new(176, 186, 202, 160);
    private static readonly ColorRgba s_gainText = new(168, 226, 186);

    private readonly VitalsClusterWidget _vitals = new();
    private readonly SlotReactions _reactions;
    private readonly ItemCardPopup _card;
    private float _selectionX = float.NaN;
    private float _lastAnimTime;
    private bool _reduceMotion;
    private bool _extras = true;

    internal HotbarWidget(ItemCardFactory cards, SlotReactions? reactions = null)
    {
        _card = cards.Card();
        _reactions = reactions ?? new SlotReactions();
    }

    /// <summary>Gets where slot <paramref name="index"/> is drawn; the selected one stands higher.</summary>
    internal static RectangleF SlotRect(int index, int selected, int viewportWidth, int viewportHeight)
    {
        float x = MathF.Floor((viewportWidth - TotalWidth) * 0.5f) + (index * (SlotSize + Gap));
        float y = viewportHeight - SlotSize - BottomMargin - (index == selected ? SelectedLift : 0f);
        return new RectangleF(x, y, SlotSize, SlotSize);
    }

    /// <summary>Gets the plate under the nine slots.</summary>
    internal static RectangleF PlateRect(int viewportWidth, int viewportHeight)
    {
        RectangleF first = SlotRect(0, -1, viewportWidth, viewportHeight);
        return new RectangleF(first.X - PlatePad, first.Y - PlatePad, TotalWidth + (PlatePad * 2f), SlotSize + (PlatePad * 2f));
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont captionFont,
        IWorldCombatView combat,
        IWorldInventoryView inventory,
        int viewportWidth,
        int viewportHeight,
        float animTime = 0f,
        bool hideHotbarSlots = false,
        Vector2? mouseScreenPos = null)
    {
        float startX = MathF.Floor((viewportWidth - TotalWidth) * 0.5f);
        _vitals.DrawSkin(spriteBatch, skin, captionFont, combat, startX, BarsTop(viewportHeight, hideHotbarSlots));
        this.Observe(inventory, animTime);
        if (hideHotbarSlots)
        {
            return;
        }

        RectangleF plate = PlateRect(viewportWidth, viewportHeight);
        HudPlate.Draw(spriteBatch, skin, in plate);
        for (int i = 0; i < SlotCount; i++)
        {
            RectangleF slot = SlotRect(i, inventory.SelectedHotbarSlot, viewportWidth, viewportHeight);
            ItemSlot item = inventory.GetInventorySlot(i);
            if (item.IsEmpty)
            {
                skin.DrawFill(spriteBatch, in slot, s_emptyFill);
                skin.DrawOutline(spriteBatch, in slot, s_emptyOutline);
            }
            else
            {
                skin.DrawFill(spriteBatch, in slot, s_filledFill);
            }

            ItemCellState state = ItemCellState.Of(inventory.Items.Rules, in item);
            ItemCell.DrawMarks(spriteBatch, skin, in slot, state with { Hover = mouseScreenPos is { } mouse && slot.Contains(mouse) });
        }
    }

    public bool TryHitTestHotbar(Vector2 mousePos, int viewportWidth, int viewportHeight, out byte slotIndex)
    {
        slotIndex = 0;
        float hotbarY = viewportHeight - SlotSize - BottomMargin;
        if (mousePos.Y < hotbarY - SelectedLift || mousePos.Y > hotbarY + SlotSize)
        {
            return false;
        }

        for (int i = 0; i < SlotCount; i++)
        {
            float sx = SlotRect(i, -1, viewportWidth, viewportHeight).X;
            if (mousePos.X >= sx && mousePos.X <= sx + SlotSize)
            {
                slotIndex = (byte)i;
                return true;
            }
        }

        return false;
    }

    public int DrawGeometry(
        GeometryBatch batch,
        IWorldCombatView combat,
        IWorldInventoryView inventory,
        IVectorArtLibrary? art,
        CombatFeedbackTracker? feedback,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        float animTime = 0f,
        bool hideHotbarSlots = false,
        GraphicsQuality quality = GraphicsQuality.Medium,
        bool reduceMotion = false,
        bool reduceFlashes = false,
        bool extras = true,
        float lowHealth = 0f)
    {
        _reduceMotion = reduceMotion;
        _extras = extras;
        float startX = MathF.Floor((viewportWidth - TotalWidth) * 0.5f);
        float barsY = BarsTop(viewportHeight, hideHotbarSlots);

        _vitals.DrawGeometry(batch, combat, feedback, startX, barsY, lowHealth, reduceMotion, reduceFlashes);
        if (hideHotbarSlots)
        {
            return -1;
        }

        int hoveredSlot = -1;
        for (int i = 0; i < SlotCount; i++)
        {
            RectangleF slotRect = SlotRect(i, inventory.SelectedHotbarSlot, viewportWidth, viewportHeight);
            if (mouseScreenPos is { } mouse && slotRect.Contains(mouse))
            {
                hoveredSlot = i;
            }

            ItemSlot item = inventory.GetInventorySlot(i);
            ItemCellState state = ItemCellState.Of(inventory.Items.Rules, in item);
            float iconScale = IconSize / ItemCell.IconSide(SlotSize) * _reactions.IconScale(i, _reduceMotion);
            ItemCell.DrawIcon(batch, art, in slotRect, in state, animTime, quality, iconScale);
        }

        this.DrawSelectionRing(batch, SlotRect(inventory.SelectedHotbarSlot, inventory.SelectedHotbarSlot, viewportWidth, viewportHeight), animTime);
        if (_extras)
        {
            this.DrawPressRings(batch, inventory.SelectedHotbarSlot, viewportWidth, viewportHeight);
        }

        return hoveredSlot;
    }

    /// <summary>Moves <paramref name="current"/> toward <paramref name="target"/> with frame-rate independent exponential easing.</summary>
    /// <param name="current">Current position (<see cref="float.NaN"/> before the first frame snaps to the target).</param>
    /// <param name="target">Target position.</param>
    /// <param name="dt">Elapsed seconds.</param>
    /// <returns>The eased position, snapped once within half a unit.</returns>
    internal static float StepSelection(float current, float target, float dt)
    {
        if (float.IsNaN(current))
        {
            return target;
        }

        float next = current + ((target - current) * (1f - MathF.Exp(-SelectionSlideRate * Math.Clamp(dt, 0f, 0.1f))));
        return MathF.Abs(target - next) < 0.5f ? target : next;
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldCombatView combat,
        IWorldInventoryView inventory,
        int viewportWidth,
        int viewportHeight,
        bool hideHotbarSlots = false)
    {
        BitmapFont numericFont = fonts.Numeric;
        float startX = MathF.Floor((viewportWidth - TotalWidth) * 0.5f);
        float barsY = BarsTop(viewportHeight, hideHotbarSlots);
        ColorRgba black = UiPalette.TextOutline;

        _vitals.DrawText(spriteBatch, numericFont, fonts.NumericCaption, combat, startX, barsY);
        if (hideHotbarSlots)
        {
            return;
        }

        for (int i = 0; i < SlotCount; i++)
        {
            RectangleF slot = SlotRect(i, inventory.SelectedHotbarSlot, viewportWidth, viewportHeight);
            ItemSlot item = inventory.GetInventorySlot(i);
            ItemCellState state = ItemCellState.Of(inventory.Items.Rules, in item);
            ColorRgba color = i == inventory.SelectedHotbarSlot ? UiPalette.TextWarm : item.IsEmpty ? s_emptyKey : UiPalette.KeyHintText;
            ItemCell.DrawText(spriteBatch, skin, fonts, in slot, in state, GameText.CompactKeyName(GameAction.Hotbar1 + i), color);
        }

        Span<char> qtyBuffer = stackalloc char[NumberText.MaxLength + 1];
        for (int i = 0; _extras && i < SlotCount; i++)
        {
            if (_reactions.TryGain(i, _reduceMotion, out int amount, out float rise, out float alpha))
            {
                qtyBuffer[0] = '+';
                int length = GameText.Numbers.Quantity(amount, qtyBuffer[1..]);
                ReadOnlySpan<char> label = qtyBuffer[..(length + 1)];
                RectangleF slot = SlotRect(i, inventory.SelectedHotbarSlot, viewportWidth, viewportHeight);
                float width = numericFont.MeasureString(label, TextLayoutOptions.Default, 1f).Width;
                Vector2 at = new(MathF.Floor(slot.X + ((slot.Width - width) * 0.5f)), MathF.Round(slot.Y - 4f - rise));
                spriteBatch.DrawOutlinedString(numericFont, label, at, s_gainText with { A = (byte)(255f * alpha) }, black with { A = (byte)(black.A * alpha) }, 1f);
            }
        }
    }

    /// <summary>Draws the card of the hovered slot's item, clear of the hotbar and the skill bar.</summary>
    internal void DrawCard(in WindowFrame frame, IWorldInventoryView inventory, int hoveredSlot)
    {
        ItemSlot item = hoveredSlot >= 0 ? inventory.GetInventorySlot(hoveredSlot) : ItemSlot.Empty;
        if (item.IsEmpty)
        {
            _card.Hide();
            return;
        }

        RectangleF anchor = SlotRect(hoveredSlot, inventory.SelectedHotbarSlot, frame.ViewportWidth, frame.ViewportHeight);
        // The card stands clear of the plate and of the skill bar above it.
        RectangleF plate = PlateRect(frame.ViewportWidth, frame.ViewportHeight);
        RectangleF skills = BottomBarLayout.GetSkillBarFrameRect(frame.ViewportWidth, frame.ViewportHeight);
        float left = MathF.Min(plate.Left, skills.Left);
        float top = MathF.Min(plate.Top, skills.Top);
        RectangleF keepClear = new(left, top, MathF.Max(plate.Right, skills.Right) - left, plate.Bottom - top);
        _card.Render(frame.CardSurface, in item, in anchor, hoveredSlot, in keepClear);
    }

    private static float BarsTop(int viewportHeight, bool hideHotbarSlots)
    {
        float xpY = hideHotbarSlots
            ? viewportHeight - BuildPaletteWidget.DockedTopFromBottom - 13f
            : viewportHeight - SlotSize - BottomMargin - 15f;
        return xpY - VitalsClusterWidget.RowHeight;
    }

    private void Observe(IWorldInventoryView inventory, float animTime)
    {
        // The gains are watched on the real slots: a thing landing in a reveal is no gain of its own.
        inventory = inventory is RevealVeil veil ? veil.Real : inventory;
        _reactions.Step(animTime);
        Span<uint> ids = stackalloc uint[SlotCount];
        Span<int> counts = stackalloc int[SlotCount];
        for (int i = 0; i < SlotCount; i++)
        {
            ItemSlot item = inventory.GetInventorySlot(i);
            ids[i] = item.IsEmpty ? 0U : item.ItemId;
            counts[i] = item.IsEmpty ? 0 : item.Quantity;
        }

        _reactions.ObserveHotbar(ids, counts, inventory.SelectedHotbarSlot, inventory.IsInventoryLoaded);
    }

    /// <summary>The 2-unit ember selection ring, sliding from the previous slot to the selected one.</summary>
    private void DrawSelectionRing(GeometryBatch batch, in RectangleF selected, float animTime)
    {
        _selectionX = _reduceMotion ? selected.X : StepSelection(_selectionX, selected.X, animTime - _lastAnimTime);
        _lastAnimTime = animTime;
        float x = MathF.Round(_selectionX);
        batch.DrawRectangle(new RectangleF(x - 1f, selected.Y - 1f, SlotSize + 2f, SlotSize + 2f), UiPalette.Ember, 2f);
    }

    private void DrawPressRings(GeometryBatch batch, int selected, int viewportWidth, int viewportHeight)
    {
        for (int i = 0; i < SlotCount; i++)
        {
            RectangleF slot = SlotRect(i, selected, viewportWidth, viewportHeight);
            PressRing.Draw(batch, _reactions, i, in slot, _reduceMotion);
        }
    }
}
