// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Mail;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Diagnostics;

/// <summary>Where the ping line stands in the HUD's right-hand column.</summary>
internal static class PingLinePlace
{
    // The round map leaves the top corners of its band empty: the line reaches this far into the left one.
    private const float IntoMapBand = 40f;

    /// <summary>Gets the line beside the minimap, or left of the clock under the mail icon when the minimap is hidden.</summary>
    public static RectangleF Rect(int viewportWidth, bool showMinimap, float columnInset)
    {
        if (showMinimap)
        {
            RectangleF band = HudColumnLayout.GetMinimapFrameRect(viewportWidth, columnInset);
            return new RectangleF(band.X + IntoMapBand - PingChip.Width, band.Y, PingChip.Width, PingChip.Height);
        }

        RectangleF clock = HudColumnLayout.GetClockRect(viewportWidth, showMinimap: false, columnInset);
        float top = MailIconWidget.Rect(in clock).Bottom + HudColumnLayout.Gap;
        return new RectangleF(clock.X - 8f - PingChip.Width, top, PingChip.Width, PingChip.Height);
    }
}
