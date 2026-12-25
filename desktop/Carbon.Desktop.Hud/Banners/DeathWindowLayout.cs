// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// Where the window of a death stands: its foot a fixed gap above the hotbar, so it stays below the body of the hero and
/// the gold that fell. The buttons hang from the foot and so do not move with the lines above them.
/// </summary>
internal static class DeathWindowLayout
{
    public const float Width = 480f;
    public const float FootAboveHotbar = 40f;

    public const float Pad = 16f;
    public const float CauseHeight = 28f;
    public const float LineHeight = 22f;
    public const float ButtonGap = 12f;
    public const float ButtonHeight = 52f;
    public const float ButtonSpacing = 16f;
    public const float ButtonWidth = (Width - (Pad * 2f) - ButtonSpacing) * 0.5f;

    /// <summary>Gets the y of the window's foot.</summary>
    public static float Foot(int viewportWidth, int viewportHeight) =>
        MathF.Floor(HotbarWidget.PlateRect(viewportWidth, viewportHeight).Y - FootAboveHotbar);

    /// <summary>Gets the window holding <paramref name="notes"/> lines under the cause, with or without the buttons.</summary>
    public static RectangleF Panel(int viewportWidth, int viewportHeight, int notes, bool buttons = true)
    {
        float height = (Pad * 2f) + CauseHeight + (notes * LineHeight) + (buttons ? ButtonGap + ButtonHeight : 0f);
        return new RectangleF(MathF.Floor((viewportWidth - Width) * 0.5f), Foot(viewportWidth, viewportHeight) - height, Width, height);
    }

    /// <summary>Gets the free Return to Spawn button.</summary>
    public static RectangleF Respawn(int viewportWidth, int viewportHeight) => new(
        MathF.Floor((viewportWidth - Width) * 0.5f) + Pad,
        Foot(viewportWidth, viewportHeight) - Pad - ButtonHeight,
        ButtonWidth,
        ButtonHeight);

    /// <summary>Gets the button that revives on the spot.</summary>
    public static RectangleF ReviveHere(int viewportWidth, int viewportHeight)
    {
        RectangleF spawn = Respawn(viewportWidth, viewportHeight);
        return new RectangleF(spawn.Right + ButtonSpacing, spawn.Y, ButtonWidth, ButtonHeight);
    }
}
