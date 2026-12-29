// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Scenes.Frame;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Scenes.Title;

/// <summary>
/// What the Profile button shows: the hero's face, on a square the size of the Language button. While the hero still
/// has the name it came with, an ember bar on the left asks for a choice.
/// </summary>
internal sealed class TitleHeroChip(HeroFace face)
{
    private const float FaceSide = 34f;
    private const float BarWidth = 3f;
    private const float SignRadius = 11.5f;

    /// <summary>Gets whether the hero has not been named yet.</summary>
    public bool IsUnnamed => string.Equals(face.Hero.Name, HeroProfile.DefaultName, StringComparison.Ordinal);

    public void DrawGeometry(GeometryBatch geometry, MenuButton button, float time)
    {
        RectangleF b = button.ContentBounds();
        Vector2 center = new(b.X + (b.Width * 0.5f), b.Y + (b.Height * 0.5f));
        if (button.Appear >= 1f && !face.Draw(geometry, center, FaceSide, time))
        {
            MenuIcons.DrawProfileIcon(geometry, center, SignRadius, UiPalette.TextPrimary);
        }

        if (this.IsUnnamed)
        {
            geometry.FillRectangle(new RectangleF(b.X, b.Y, BarWidth, b.Height), UiPalette.Ember.WithAlphaFactor(button.Appear));
        }
    }
}
