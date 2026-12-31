// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Settings.Pages;

/// <summary>
/// Where the rows of the Local Network page stand, from the panel's origin. What follows the addresses starts under the last
/// one shown (<c>rows</c>), so that a short list leaves no hole.
/// </summary>
internal static class SettingsLanLayout
{
    internal const float Width = SettingsModalLayout.OptionsPanelW;
    internal const float Height = 540f;
    internal const int AddressRows = 4;
    internal const int GuestRows = 7;

    private const float Pitch = 36f;
    private const float RowHeight = 32f;
    private const float Inner = Width - (2f * UiMetrics.WindowInset);
    private const float Column = (Inner - UiMetrics.WindowCardGap) / 2f;

    internal static RectangleF Status(float ox, float oy) => new(ox + UiMetrics.WindowInset, oy + 52f, Inner, 24f);

    internal static RectangleF AddressHeading(float ox, float oy) => new(ox + UiMetrics.WindowInset, oy + 82f, Inner, 22f);

    internal static RectangleF Address(float ox, float oy, int row) =>
        new(ox + UiMetrics.WindowInset, oy + 108f + (row * Pitch), Inner, RowHeight);

    internal static RectangleF Copy(float ox, float oy, int row)
    {
        RectangleF address = Address(ox, oy, row);
        return new RectangleF(address.Right - 136f, address.Y, 136f, address.Height);
    }

    internal static RectangleF Hint(float ox, float oy, int rows, int line) =>
        new(ox + UiMetrics.WindowInset, oy + BelowAddresses(rows) + (line * 22f), Inner, 22f);

    internal static RectangleF GuestHeading(float ox, float oy, int rows) =>
        new(ox + UiMetrics.WindowInset, oy + BelowAddresses(rows) + 52f, Inner, 22f);

    internal static RectangleF Guest(float ox, float oy, int rows, int index) => new(
        ox + UiMetrics.WindowInset + (index % 2 * (Column + UiMetrics.WindowCardGap)),
        oy + BelowAddresses(rows) + 78f + (index / 2 * Pitch),
        Column,
        RowHeight);

    internal static RectangleF SendOut(float ox, float oy, int rows, int index)
    {
        RectangleF guest = Guest(ox, oy, rows, index);
        return new RectangleF(guest.Right - 112f, guest.Y, 112f, guest.Height);
    }

    internal static RectangleF Close(float ox, float oy) => new(ox + UiMetrics.WindowInset, oy + Height - 56f, Column, 40f);

    internal static RectangleF Done(float ox, float oy) =>
        new(ox + UiMetrics.WindowInset + Column + UiMetrics.WindowCardGap, oy + Height - 56f, Column, 40f);

    private static float BelowAddresses(int rows) => 112f + (Math.Clamp(rows, 1, AddressRows) * Pitch);
}
