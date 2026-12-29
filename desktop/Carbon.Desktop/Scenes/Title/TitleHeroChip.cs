// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Scenes.Frame;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Title;

/// <summary>
/// What the Profile button shows: the hero's face and name. While the hero still has the name it came with, an ember
/// bar on the left asks for a choice.
/// </summary>
internal sealed class TitleHeroChip(HeroFace face)
{
    /// <summary>The width of the chip.</summary>
    public const float Width = 190f;

    private const float FaceSide = 34f;
    private const float FaceCentre = 27f;
    private const float NameLeft = 52f;
    private const float BarWidth = 3f;
    private const float SignRadius = 11.5f;

    /// <summary>Gets whether the hero has not been named yet.</summary>
    public bool IsUnnamed => string.Equals(face.Hero.Name, HeroProfile.DefaultName, StringComparison.Ordinal);

    public void DrawGeometry(GeometryBatch geometry, MenuButton button, float time)
    {
        RectangleF b = button.ContentBounds();
        Vector2 center = new(b.X + FaceCentre, b.Y + (b.Height * 0.5f));
        if (button.Appear >= 1f && !face.Draw(geometry, center, FaceSide, time))
        {
            MenuIcons.DrawProfileIcon(geometry, center, SignRadius, UiPalette.TextPrimary);
        }

        if (this.IsUnnamed)
        {
            geometry.FillRectangle(new RectangleF(b.X, b.Y, BarWidth, b.Height), UiPalette.Ember.WithAlphaFactor(button.Appear));
        }
    }

    public void DrawName(SpriteBatch spriteBatch, BitmapFont font, MenuButton button)
    {
        RectangleF b = button.ContentBounds();
        ColorRgba color = button.IsHovered || button.IsFocused ? UiPalette.TextWarm : UiPalette.TextPrimary;
        UiText.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            face.Hero.Name,
            new Vector2(b.X + NameLeft, MathF.Floor(b.Y + ((b.Height - font.LineHeight) * 0.5f))),
            b.Width - NameLeft - 8f,
            color.WithAlphaFactor(button.Appear),
            UiPalette.TextOutline.WithAlphaFactor(button.Appear),
            1f);
    }
}
