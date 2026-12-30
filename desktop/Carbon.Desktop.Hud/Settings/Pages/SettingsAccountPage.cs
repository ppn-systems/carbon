// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Settings.Pages;

/// <summary>The Account page (ADR-127): the password form as a page of the window.</summary>
internal sealed class SettingsAccountPage : SettingsPageView
{
    /// <summary>Gets or sets the form; the HUD state holds it, so a scene can take its request.</summary>
    public SettingsAccountForm Form { get; set; } = new();

    public override SettingsPage Id => SettingsPage.Account;

    public override string HeadingKey => "account.title";

    // On this page the password change is the one primary action.
    public override UiButtonKind DoneKind => UiButtonKind.Secondary;

    public override void CollectStops(HudFocusTargets targets, float ox, float oy)
    {
        for (int i = 0; i < SettingsAccountForm.StopCount; i++)
        {
            targets.Add(SettingsAccountForm.StopRect(ox, oy, i));
        }
    }

    // The form keeps its request for the scene to take (SettingsAccountForm.TryTakeRequest), so no action comes of it.
    public override SettingsModalAction Click(Vector2 point, float ox, float oy)
    {
        _ = this.Form.HandleClick(point, ox, oy);
        return SettingsModalAction.None;
    }

    public override void DrawSkin(in SettingsSkinPass pass, float ox, float oy) =>
        this.Form.DrawSkin(pass.SpriteBatch, pass.Skin, ox, oy, pass.Mouse);

    public override void DrawGeometry(in SettingsGeometryPass pass, float ox, float oy) => this.Form.DrawGeometry(pass.Geometry, pass.Font);

    public override void DrawText(SpriteBatch spriteBatch, BitmapFont font, float ox, float oy) => this.Form.DrawText(spriteBatch, font, ox, oy);

    public override void Enter() => this.Form.Clear();

    public override void Leave() => this.Form.Clear();
}
