// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>The name menu on the canvas: its place, the entry under the pointer and its drawing.</summary>
/// <param name="menu">The menu.</param>
internal sealed class ChatNameMenuView(ChatNameMenu menu)
{
    private const float Width = 132f;
    private const float ItemHeight = 24f;
    private const float TextScale = 0.8f;

    private static readonly ColorRgba s_hover = new(224, 202, 152, 46);
    private static readonly ColorRgba s_danger = new(252, 165, 165, 255);

    /// <summary>Gets where a menu opened by a click stands: above the pointer, not above the panel.</summary>
    public Vector2 AnchorFor(Vector2 click, in RectangleF panel) =>
        new(click.X, MathF.Max(panel.Y, click.Y - (ItemHeight * menu.Entries.Count)));

    /// <summary>Gets the entry under <paramref name="mouse"/>, if the pointer is on the menu.</summary>
    public ChatMenuEntry? Hit(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        RectangleF rect = this.Rect(viewportWidth, viewportHeight);
        return rect.Contains(mouse) ? menu.Entries[this.IndexAt(mouse, in rect)] : null;
    }

    public void Draw(SpriteBatch spriteBatch, GeometryBatch geometry, NineSliceUiSkin skin, BitmapFont font, in Matrix4x4 screenProj, int viewportWidth, int viewportHeight, Vector2? hoverMouse)
    {
        RectangleF rect = this.Rect(viewportWidth, viewportHeight);
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        skin.DrawCard(spriteBatch, in rect, UiPalette.BorderOuter);
        spriteBatch.End();

        if (hoverMouse is Vector2 mouse && rect.Contains(mouse))
        {
            geometry.Begin(screenProj);
            RectangleF hovered = new(rect.X + 3f, rect.Y + 2f + (this.IndexAt(mouse, in rect) * ItemHeight), rect.Width - 6f, ItemHeight);
            geometry.FillRectangle(in hovered, s_hover);
            geometry.End();
        }

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        for (int i = 0; i < menu.Entries.Count; i++)
        {
            ChatMenuEntry entry = menu.Entries[i];
            RectangleF item = new(rect.X, rect.Y + 2f + (i * ItemHeight), rect.Width, ItemHeight);
            ColorRgba color = entry.IsDangerous ? s_danger : UiPalette.TextPrimary;
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get(entry.TextKey), in item, color, UiPalette.TextOutline, TextScale);
        }

        spriteBatch.End();
    }

    private int IndexAt(Vector2 mouse, in RectangleF rect) =>
        Math.Clamp((int)((mouse.Y - rect.Y - 2f) / ItemHeight), 0, menu.Entries.Count - 1);

    private RectangleF Rect(int viewportWidth, int viewportHeight)
    {
        float x = MathF.Min(menu.Anchor.X, viewportWidth - Width - 4f);
        float height = (ItemHeight * menu.Entries.Count) + 4f;
        float y = MathF.Min(menu.Anchor.Y, viewportHeight - height - 4f);
        return new RectangleF(x, y, Width, height);
    }
}
