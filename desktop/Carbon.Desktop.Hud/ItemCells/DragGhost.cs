// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.ItemCells;

/// <summary>The stack under the pointer while it is carried: its icon and its amount.</summary>
internal static class DragGhost
{
    public const float IconSide = 44f;
    public const byte Alpha = 230;

    public static void DrawIcon(GeometryBatch batch, IVectorArtLibrary? art, in ItemCellState item, Vector2 pointer, float time, GraphicsQuality quality)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!item.Empty && art is not null && art.TryGetItem(item.ItemId, out CompiledItemVectorArt? icon))
        {
            InterfaceArt.Gear(batch, icon, pointer, IconSide, item.Level, item.Glow, time, quality, Alpha);
        }
    }

    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, int amount, Vector2 pointer)
    {
        if (amount <= 1)
        {
            return;
        }

        Span<char> text = stackalloc char[NumberText.MaxLength];
        int length = GameText.Numbers.Quantity(amount, text);
        spriteBatch.DrawOutlinedString(font, text[..length], pointer + new Vector2(8f, 5f), UiPalette.TextPrimary, UiPalette.TextOutline, 1f);
    }
}
