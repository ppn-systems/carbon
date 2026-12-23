// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// Fixed layout of the forge window (<see cref="ForgeAnvilModalWidget"/>): panel size, gear-list and material rows,
/// and the rectangles shared by drawing and hit testing. Extracted from the widget (audit round 2, SRP); values are
/// unchanged.
/// </summary>
internal static class ForgeAnvilLayout
{
    internal const float PanelW = 684f;
    internal const float PanelH = 480f;
    internal const int MaxVisibleGearRows = 7;
    internal const float RowH = 48f;
    internal const int MaxMaterialRows = 3;
    internal const float MaterialRowY = 216f;
    internal const float MaterialRowH = 22f;
    internal const float OutcomeBarY = 302f;

    /// <summary>Left edge of the detail column (stage, materials, outcome bar, buttons).</summary>
    internal const float ColumnX = 310f;

    /// <summary>Width of the detail column.</summary>
    internal const float ColumnW = 336f;

    /// <summary>Left edge of the target info beside the stage (name, step, risk).</summary>
    internal const float InfoX = 440f;

    /// <summary>Width of the target info, from <see cref="InfoX"/> to the detail card's inner right edge.</summary>
    internal const float InfoWidth = DetailCardX + DetailCardW - InfoX - 12f;

    private const float DetailCardX = 290f;
    private const float DetailCardW = 378f;

    /// <summary>Left edge of the second chance column under the outcome bar.</summary>
    internal const float ChanceColumnX = 480f;

    /// <summary>Baseline of the section headings under the title bar.</summary>
    internal const float HeadingY = 52f;

    internal static (float Ox, float Oy) ComputeOrigin(int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - PanelW) * 0.5f), MathF.Floor((viewportHeight - PanelH) * 0.5f));

    internal static RectangleF GetCloseButtonRect(float ox, float oy) => UiWindowFrame.CloseRect(new RectangleF(ox, oy, PanelW, PanelH));

    internal static RectangleF GetScrollUpRect(float ox, float oy) => new(ox + 232f, oy + 50f, 18f, 18f);

    internal static RectangleF GetScrollDownRect(float ox, float oy) => new(ox + 254f, oy + 50f, 18f, 18f);

    /// <summary>Visible gear list row <paramref name="visibleIndex"/>.</summary>
    internal static RectangleF GetGearRowRect(float ox, float oy, int visibleIndex) =>
        new(ox + 26f, oy + 76f + (visibleIndex * (RowH + 4f)), 244f, RowH);

    /// <summary>Gear list icon centre of visible row <paramref name="visibleIndex"/>.</summary>
    internal static Vector2 GetGearIconCenter(float ox, float oy, int visibleIndex)
    {
        RectangleF row = GetGearRowRect(ox, oy, visibleIndex);
        return new Vector2(row.X + 22f, row.Y + 24f);
    }

    /// <summary>Card behind the gear list.</summary>
    internal static RectangleF GetListCardRect(float ox, float oy) => new(ox + 16f, oy + 44f, 264f, 420f);

    /// <summary>Card behind the detail column.</summary>
    internal static RectangleF GetDetailCardRect(float ox, float oy) => new(ox + DetailCardX, oy + 44f, DetailCardW, 420f);

    /// <summary>The success / no change / downgrade / destroy odds bar.</summary>
    internal static RectangleF GetOutcomeBarRect(float ox, float oy) => new(ox + ColumnX, oy + OutcomeBarY, ColumnW, 12f);

    internal static RectangleF GetStageRect(float ox, float oy) => new(ox + 306f, oy + 74f, 120f, 112f);

    /// <summary>Protection picker button <paramref name="index"/> (<c>-1</c> = no scroll) of <paramref name="count"/> scrolls.</summary>
    internal static RectangleF GetProtectionRect(float ox, float oy, int index, int count)
    {
        float w = (ColumnW - (count * 6f)) / (count + 1);
        return new RectangleF(ox + ColumnX + ((index + 1) * (w + 6f)), oy + 362f, w, 26f);
    }

    internal static RectangleF GetForgeButtonRect(float ox, float oy) => new(ox + ColumnX, oy + 404f, ColumnW, 40f);

    /// <summary>Number of header tabs.</summary>
    internal const int TabCount = 3;

    /// <summary>Header tab <paramref name="index"/> (<c>0</c> = Enhance, <c>1</c> = Enchant, ADR-052; <c>2</c> = Sockets, ADR-093).</summary>
    internal static RectangleF GetTabRect(float ox, float oy, int index) => new(ox + 236f + (index * 92f), oy + 10f, 88f, 24f);
}
