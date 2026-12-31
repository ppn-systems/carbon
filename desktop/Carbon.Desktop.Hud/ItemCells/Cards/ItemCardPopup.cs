// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.ItemCells.Cards;

/// <summary>
/// The card of the hovered or keyboard-focused item, in every window that shows one: collected, measured, placed beside its
/// cell and drawn on top of the window. It takes no clicks.
/// </summary>
internal sealed class ItemCardPopup(bool showValue = true, bool comparesHeld = true)
{
    private readonly ItemCard _card = new(showValue, comparesHeld);
    private readonly ItemCardLayout _layout = new();
    private readonly CardFade _fade = new();

    public ItemCardContent Content => _card.Content;

    /// <summary>Gets where the card was drawn last; empty when it was not.</summary>
    public RectangleF Bounds { get; private set; }

    /// <summary>Forgets the card, when nothing is hovered.</summary>
    public void Hide()
    {
        _fade.Reset();
        this.Bounds = default;
    }

    /// <summary>Gets where the card of <paramref name="item"/> goes, without drawing it.</summary>
    public RectangleF Place(
        IWorldCombatView combat, IWorldInventoryView inventory,
        GameFontSet fonts,
        in ItemSlot item,
        in RectangleF anchor,
        int viewportWidth,
        int viewportHeight,
        int slot = -1,
        in RectangleF keepClear = default,
        ItemCardActions actions = ItemCardActions.None,
        bool favorite = false)
    {
        ItemCardContent content = _card.Fill(combat, inventory, in item, slot, actions, favorite);
        if (content.IsEmpty)
        {
            return default;
        }

        _layout.Measure(content, fonts);
        return CardPlacement.Place(new Vector2(ItemCardLayout.Width, _layout.Height), in anchor, viewportWidth, viewportHeight, in keepClear);
    }

    /// <summary>Draws the card of an item that sits in no slot: whole, at full durability.</summary>
    public void RenderUnowned(in HudWindowFrame frame, uint itemId, int quantity, in RectangleF anchor)
    {
        float durability = frame.World.Items.Rules.Items.TryGet(itemId, out ItemArchetype? definition) ? definition.MaxDurability : 0f;
        ItemSlot item = new(itemId, quantity, Durability: durability);
        this.Render(frame.CardSurface, in item, in anchor);
    }

    /// <summary>Fills and draws the card of <paramref name="item"/> beside <paramref name="anchor"/>, in passes of its own.</summary>
    public void Render(
        in CardSurface surface,
        in ItemSlot item,
        in RectangleF anchor,
        int slot = -1,
        in RectangleF keepClear = default,
        ItemCardActions actions = ItemCardActions.None,
        bool favorite = false)
    {
        CardCanvas canvas = surface.Canvas;
        ArgumentNullException.ThrowIfNull(canvas.SpriteBatch);
        ArgumentNullException.ThrowIfNull(canvas.Geometry);
        RectangleF box = this.Place(
            surface.World, surface.World, canvas.Fonts, in item, in anchor, surface.ViewportWidth, surface.ViewportHeight, slot, in keepClear,
                actions, favorite);
        if (box.Width <= 0f)
        {
            this.Hide();
            return;
        }

        this.Bounds = box;
        float alpha = _fade.Alpha(HashCode.Combine(slot, item.ItemId, item.InstanceId, (int)anchor.X, (int)anchor.Y), surface.Time);
        if (alpha <= 0f)
        {
            return;
        }

        canvas.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: canvas.ScreenProj);
        ItemCardPainter.Draw(canvas.SpriteBatch, canvas.Skin, _card.Content, _layout, in box, alpha);
        canvas.SpriteBatch.End();
        canvas.Geometry.Begin(canvas.ScreenProj);
        ItemCardPainter.DrawIcon(canvas.Geometry, canvas.Art, _card.Content, in box, surface.Time, surface.Quality, alpha);
        canvas.Geometry.End();
        canvas.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: canvas.ScreenProj);
        ItemCardPainter.DrawText(canvas.SpriteBatch, canvas.Fonts, _card.Content, _layout, in box, alpha);
        canvas.SpriteBatch.End();
    }
}
