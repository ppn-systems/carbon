// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Build;

/// <summary>The orders: demolish, repair, pack up and take the roof off.</summary>
internal static class BuildOrdersView
{
    private static readonly BuildToolMode[] s_tools =
    [
        BuildToolMode.Demolish,
        BuildToolMode.Repair,
        BuildToolMode.Uninstall,
        BuildToolMode.NoRoof,
    ];

    private static readonly string[] s_keys =
    [
        "build.palette.order.demolish",
        "build.palette.order.repair",
        "build.palette.order.uninstall",
        "build.palette.order.no_roof",
    ];

    /// <summary>Gets the name of the order under <paramref name="mouse"/>, or else of the one in hand.</summary>
    public static string? Describe(BuildPaletteState state, in RectangleF panel, Vector2? mouse)
    {
        int hovered = Hit(in panel, mouse);
        if (hovered >= 0)
        {
            return GameText.Get(s_keys[hovered]);
        }

        for (int i = 0; i < s_tools.Length; i++)
        {
            if (s_tools[i] == state.ToolMode)
            {
                return GameText.Get(s_keys[i]);
            }
        }

        return null;
    }

    public static bool TryClick(Vector2 mouse, in RectangleF panel, BuildPaletteState state)
    {
        int hit = Hit(in panel, mouse);
        if (hit < 0)
        {
            return false;
        }

        state.SelectOrderTool(s_tools[hit]);
        return true;
    }

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BuildPaletteState state, in RectangleF panel, Vector2? mouse)
    {
        for (int i = 0; i < s_tools.Length; i++)
        {
            RectangleF rect = BuildPaletteLayout.GetOrderRect(in panel, i, s_tools.Length);
            UiRow.Draw(spriteBatch, skin, in rect, Hit(in panel, mouse) == i, state.ToolMode == s_tools[i]);
        }
    }

    public static void DrawGeometry(GeometryBatch batch, in RectangleF panel)
    {
        for (int i = 0; i < s_tools.Length; i++)
        {
            RectangleF rect = BuildPaletteLayout.GetOrderRect(in panel, i, s_tools.Length);
            ColorRgba accent = s_tools[i] == BuildToolMode.Demolish ? UiPalette.DangerText : UiPalette.TextPrimary;
            BuildPaletteGlyphs.DrawOrderIcon(
                batch, s_tools[i], new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + 40f), accent, UiPalette.DangerText);
        }
    }

    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, BuildPaletteState state, in RectangleF panel)
    {
        for (int i = 0; i < s_tools.Length; i++)
        {
            RectangleF rect = BuildPaletteLayout.GetOrderRect(in panel, i, s_tools.Length);
            RectangleF label = new(rect.X + 4f, rect.Y + 66f, rect.Width - 8f, 20f);
            NineSliceUiSkin.DrawCenteredTruncatedText(
                spriteBatch,
                font,
                GameText.Get(s_keys[i]),
                in label,
                label.Width,
                state.ToolMode == s_tools[i] ? UiPalette.TextWarm : UiPalette.TextPrimary,
                UiPalette.TextOutline,
                UiMetrics.BodyScale);
        }
    }

    private static int Hit(in RectangleF panel, Vector2? mouse)
    {
        for (int i = 0; mouse is { } at && i < s_tools.Length; i++)
        {
            if (BuildPaletteLayout.GetOrderRect(in panel, i, s_tools.Length).Contains(at))
            {
                return i;
            }
        }

        return -1;
    }
}
