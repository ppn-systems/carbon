// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Economy.Vendor;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Stations;

/// <summary>Where the switch buttons stand: in the header, left of the close cross and clear of it.</summary>
internal static class StationSwitchLayout
{
    internal const float Side = 30f;
    internal const float Between = 4f;

    /// <summary>Room between the last button and the close cross, so that a miss does not close the window.</summary>
    internal const float ClearOfClose = 18f;

    /// <summary>Gets the button at <paramref name="index"/> of <paramref name="count"/>, counted from the left.</summary>
    internal static RectangleF Button(in RectangleF window, int index, int count)
    {
        RectangleF close = UiWindowFrame.CloseRect(in window);
        float x = close.X - ClearOfClose - ((count - index) * Side) - ((count - 1 - index) * Between);
        return new RectangleF(x, close.Y, Side, Side);
    }

    /// <summary>Gets the left edge of what the header's right side takes: the switch, or the close cross without one.</summary>
    internal static float Left(in RectangleF window, in StationOffer offer) =>
        offer.IsSwitch ? Button(in window, 0, offer.Count).X : UiWindowFrame.CloseRect(in window).X;
}
