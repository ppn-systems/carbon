// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.ItemCells;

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
        IWorldReadModel world,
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
        ItemCardContent content = _card.Fill(world, in item, slot, actions, favorite);
        if (content.IsEmpty)
        {
            return default;
        }

        _layout.Measure(content, fonts);
        return CardPlacement.Place(new Vector2(ItemCardLayout.Width, _layout.Height), in anchor, viewportWidth, viewportHeight, in keepClear);
    }

    /// <summary>Draws the card over the window of <paramref name="frame"/>.</summary>
    public void Render(
        in HudWindowFrame frame,
        in ItemSlot item,
        in RectangleF anchor,
        int slot = -1,
        in RectangleF keepClear = default,
        ItemCardActions actions = ItemCardActions.None,
        bool favorite = false) =>
        this.Render(
            frame.SpriteBatch, frame.Geometry, frame.Skin, frame.Fonts, frame.Art, frame.ScreenProj, frame.World, in item, in anchor,
            frame.ViewportWidth, frame.ViewportHeight, frame.AnimTime, frame.Quality, slot, in keepClear, actions, favorite);

    /// <summary>Draws the card of an item that sits in no slot: whole, at full durability.</summary>
    public void RenderUnowned(in HudWindowFrame frame, uint itemId, int quantity, in RectangleF anchor)
    {
        float durability = frame.World.Items.Rules.Items.TryGet(itemId, out ItemArchetype? definition) ? definition.MaxDurability : 0f;
        ItemSlot item = new(itemId, quantity, Durability: durability);
        this.Render(in frame, in item, in anchor);
    }

    /// <summary>Fills and draws the card of <paramref name="item"/> beside <paramref name="anchor"/>, in passes of its own.</summary>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IVectorArtLibrary? art,
        in Matrix4x4 screenProj,
        IWorldReadModel world,
        in ItemSlot item,
        in RectangleF anchor,
        int viewportWidth,
        int viewportHeight,
        float time,
        GraphicsQuality quality,
        int slot = -1,
        in RectangleF keepClear = default,
        ItemCardActions actions = ItemCardActions.None,
        bool favorite = false)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        RectangleF box = this.Place(world, fonts, in item, in anchor, viewportWidth, viewportHeight, slot, in keepClear, actions, favorite);
        if (box.Width <= 0f)
        {
            this.Hide();
            return;
        }

        this.Bounds = box;
        float alpha = _fade.Alpha(HashCode.Combine(slot, item.ItemId, item.InstanceId, (int)anchor.X, (int)anchor.Y), time);
        if (alpha <= 0f)
        {
            return;
        }

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        ItemCardPainter.Draw(spriteBatch, skin, _card.Content, _layout, in box, alpha);
        spriteBatch.End();
        geometryBatch.Begin(screenProj);
        ItemCardPainter.DrawIcon(geometryBatch, art, _card.Content, in box, time, quality, alpha);
        geometryBatch.End();
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        ItemCardPainter.DrawText(spriteBatch, fonts, _card.Content, _layout, in box, alpha);
        spriteBatch.End();
    }
}
