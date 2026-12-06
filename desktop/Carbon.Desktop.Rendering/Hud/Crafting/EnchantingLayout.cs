// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Hud.Crafting;

/// <summary>
/// Rectangles of the forge window's Enchant tab (<see cref="EnchantingPanel"/>, ADR-052): pips, scroll slot, line rows,
/// scroll choices and the cost anchors. Pure geometry shared by drawing and hit-testing; extracted from the panel with
/// values unchanged.
/// </summary>
internal static class EnchantingLayout
{
    /// <summary>Number of scroll choices.</summary>
    internal const int ChoiceCount = 5;
    internal const float LineRowY = 200f;
    internal const float LineRowH = 24f;
    internal const float ChoiceY = 326f;
    internal const float ChoiceH = 40f;
    internal const float PipStep = 20f;

    internal static Vector2 PipCenter(float ox, float oy, int index) => new(ox + ForgeAnvilLayout.InfoX + 8f + (index * PipStep), oy + 112f);

    internal static RectangleF ScrollSlotRect(float ox, float oy) => new(ox + ForgeAnvilLayout.InfoX, oy + 132f, 48f, 48f);

    internal static Vector2 CostAnchor(float ox, float oy) => new(ox + 500f, oy + 146f);

    internal static Vector2 ActionCoinAnchor(float ox, float oy)
    {
        RectangleF action = ForgeAnvilLayout.GetForgeButtonRect(ox, oy);
        return new Vector2(action.Right - 80f, action.Y + (action.Height * 0.5f));
    }

    /// <summary>Gets line row <paramref name="index"/>.</summary>
    internal static RectangleF LineRect(float ox, float oy, int index) => new(ox + ForgeAnvilLayout.ColumnX, oy + LineRowY + (index * LineRowH), ForgeAnvilLayout.ColumnW, LineRowH - 2f);

    /// <summary>Gets scroll choice button <paramref name="index"/>.</summary>
    internal static RectangleF ChoiceRect(float ox, float oy, int index)
    {
        float w = (ForgeAnvilLayout.ColumnW - ((ChoiceCount - 1) * 6f)) / ChoiceCount;
        return new RectangleF(ox + ForgeAnvilLayout.ColumnX + (index * (w + 6f)), oy + ChoiceY, w, ChoiceH);
    }

    /// <summary>Gets the hover/click area around the upgrade pips.</summary>
    internal static RectangleF PipsRect(float ox, float oy) =>
        new(PipCenter(ox, oy, 0).X - 8f, PipCenter(ox, oy, 0).Y - 8f, 4f * PipStep, 16f);
}
