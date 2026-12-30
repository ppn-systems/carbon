// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Settings.Mods;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings.Pages;

/// <summary>The Mods page (ADR-071) as a page of the window: <see cref="SettingsModsPage"/> over the pack list in hand.</summary>
internal sealed class SettingsModsView(Func<double> clock) : SettingsPageView
{
    private readonly SettingsModsPage _page = new();

    /// <summary>Gets or sets the pack list the page shows.</summary>
    public ModChoice Choice { get; set; } = new();

    public override SettingsPage Id => SettingsPage.Mods;

    public override string HeadingKey => "settings.mods_title";

    public override bool MovesOwnFocus => true;

    public override SettingsModalAction Click(Vector2 point, float ox, float oy) => _page.HandleClick(point, this.Choice, ox, oy);

    public bool Scroll(int wheelDelta, Vector2 point, float ox, float oy) => _page.HandleScroll(wheelDelta, point, this.Choice, ox, oy);

    public ModsPageRequest Update(in KeyboardSnapshot keyboard, Vector2 pointer, bool pressed, bool down, float ox, float oy) =>
        _page.Update(in keyboard, pointer, pressed, down, this.Choice, ox, oy);

    public override void DrawSkin(in SettingsSkinPass pass, float ox, float oy) =>
        _page.DrawSkin(pass.SpriteBatch, pass.Skin, this.Choice, ox, oy, pass.Mouse, pass.Icons, pass.Device);

    public override void DrawGeometry(in SettingsGeometryPass pass, float ox, float oy)
    {
        float time = (float)clock();
        _page.DrawGeometry(pass.Geometry, pass.Font, this.Choice, ox, oy, pass.Mouse, time, pass.Icons, pass.Device);
        if (_page.FocusedButton == SettingsModsPage.NoButton)
        {
            return;
        }

        RectangleF focused = _page.FocusedButton == SettingsModsPage.DoneStop
            ? GetDoneButtonRect(ox, oy, ModsPanelW, SettingsPage.Mods, this.Context.IsOwnWorld)
            : UiWindowFrame.CloseRect(new RectangleF(ox, oy, ModsPanelW, ModsPanelH));
        MenuButton.DrawFocusRing(pass.Geometry, in focused, time);
    }

    public override void DrawText(SpriteBatch spriteBatch, BitmapFont font, float ox, float oy) => _page.DrawText(spriteBatch, font, this.Choice, ox, oy);

    public override void Enter() => _page.Rewind();
}
