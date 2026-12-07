// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Hud;

/// <summary>
/// Layout of the Pause/Options window (<see cref="SettingsModalWidget"/>): the panel size of each page, the menu buttons,
/// the option grid and the Done button. Pure geometry shared by drawing and hit-testing; extracted from the widget with
/// values unchanged.
/// </summary>
internal static class SettingsModalLayout
{
    internal const float MenuPanelW = 440f;
    internal const float MenuPanelH = 252f;
    internal const float OptionsPanelW = 580f;
    internal const float OptionsPanelH = 398f;
    internal const float ControlsPanelW = 600f;
    internal const float ControlsPanelH = 520f;
    internal const float ControlsFirstRowY = 94f;
    internal const float ControlsRowStep = 30f;
    internal const float ControlsCardHeight = 404f;

    /// <summary>Gets the panel origin and size of <paramref name="page"/>, centred in the viewport.</summary>
    internal static (float Ox, float Oy, float Width, float Height) Frame(SettingsPage page, int viewportWidth, int viewportHeight)
    {
        (float w, float h) = page switch
        {
            SettingsPage.Options or SettingsPage.Audio => (OptionsPanelW, OptionsPanelH),
            SettingsPage.Controls => (ControlsPanelW, ControlsPanelH),
            SettingsPage.Menu or _ => (MenuPanelW, MenuPanelH),
        };
        (float ox, float oy) = OriginFor(w, h, viewportWidth, viewportHeight);
        return (ox, oy, w, h);
    }

    /// <summary>Gets an option button rectangle in row <paramref name="row"/> (<c>0..3</c>), col <paramref name="col"/> (<c>0..1</c>).</summary>
    internal static RectangleF GetOptionButtonRect(float ox, float oy, int row, int col) =>
        new(ox + 20f + (col * 278f), oy + 58f + (row * 52f), 262f, 42f);

    internal static (float Ox, float Oy) OriginFor(float w, float h, int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - w) * 0.5f), MathF.Floor((viewportHeight - h) * 0.5f));

    internal static RectangleF GetMenuBackToGameRect(float ox, float oy) => new(ox + 40f, oy + 62f, 360f, 44f);

    internal static RectangleF GetMenuOptionsRect(float ox, float oy) => new(ox + 40f, oy + 118f, 112f, 44f);

    internal static RectangleF GetMenuAudioRect(float ox, float oy) => new(ox + 164f, oy + 118f, 112f, 44f);

    internal static RectangleF GetMenuControlsRect(float ox, float oy) => new(ox + 288f, oy + 118f, 112f, 44f);

    internal static RectangleF GetMenuReturnToTitleRect(float ox, float oy) => new(ox + 40f, oy + 174f, 360f, 44f);

    internal static RectangleF GetDoneButtonRect(float ox, float oy, float panelW, SettingsPage page)
    {
        float y = page == SettingsPage.Controls ? oy + 466f : oy + 334f;
        return new(ox + MathF.Floor((panelW - 240f) * 0.5f), y, 240f, 40f);
    }
}
