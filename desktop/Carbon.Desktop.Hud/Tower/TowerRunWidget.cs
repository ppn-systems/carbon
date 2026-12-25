// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Tower;

namespace Carbon.Desktop.Hud.Tower;

/// <summary>
/// The run display in the arena (ADR-095): floor, monsters left, time, and the button that gives the run up. It sits at the
/// top centre, under the target frame.
/// </summary>
internal sealed class TowerRunWidget
{
    private const float PanelW = 340f;
    private const float PanelH = 66f;

    private readonly CachedLabel<(int Floor, int Version)> _floor = new();
    private readonly CachedLabel<(TowerPhase Phase, int Floor, int Monsters, int Seconds, int Version)> _state = new();

    public static RectangleF Panel(int viewportWidth, float top = HudTopStack.InstanceTop) =>
        new(MathF.Round((viewportWidth - PanelW) * 0.5f), top, PanelW, PanelH);

    /// <summary>Gets the display's place in the top stack while <paramref name="view"/> runs.</summary>
    public static TopCard CardOf(in TowerView view) => view.IsRunning ? new TopCard(PanelW, PanelH) : default;

    /// <summary>The line under the floor: the fight, the rest before the next floor, or the moment on the top.</summary>
    public static string StateKey(TowerPhase phase, int floor) =>
        phase != TowerPhase.Break ? "tower.run.fight" : floor >= TowerRules.FloorCount ? "tower.run.top" : "tower.run.rest";

    public static RectangleF LeaveButton(int viewportWidth, float top = HudTopStack.InstanceTop)
    {
        RectangleF panel = Panel(viewportWidth, top);
        return new RectangleF(panel.X + PanelW - 96f, panel.Y + 8f, 88f, 26f);
    }

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in TowerView view, int viewportWidth, Vector2? mouse, bool pointerDown, float top = HudTopStack.InstanceTop)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(skin);
        if (!view.IsRunning)
        {
            return;
        }

        RectangleF panel = Panel(viewportWidth, top);
        skin.DrawFill(spriteBatch, in panel, UiPalette.GlassWindow);
        skin.DrawOutline(spriteBatch, in panel, UiPalette.Hairline);
        RectangleF leave = LeaveButton(viewportWidth, top);
        UiButton.Draw(spriteBatch, skin, in leave, UiButtonKind.Danger, UiButton.Resolve(in leave, mouse, pointerDown));
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in TowerView view, int viewportWidth, bool askingToLeave = false, float top = HudTopStack.InstanceTop)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        if (!view.IsRunning)
        {
            return;
        }

        ColorRgba outline = UiPalette.TextOutline;
        int version = GameText.Current.Version;
        RectangleF panel = Panel(viewportWidth, top);
        string floor = _floor.Get((view.Floor, version), static k => GameText.Format("tower.run.floor", new TextArg("floor", k.Floor)));
        spriteBatch.DrawOutlinedString(font, floor, new Vector2(panel.X + 14f, panel.Y + 12f), UiPalette.TextWarm, outline, 1, UiMetrics.TitleScale);
        string state = _state.Get(
            (view.Phase, view.Floor, view.MonstersLeft, view.SecondsLeft, version),
            static k => GameText.Format(
                StateKey(k.Phase, k.Floor),
                new TextArg("count", k.Monsters),
                new TextArg("minutes", k.Seconds / 60),
                new TextArg("seconds", k.Phase == TowerPhase.Break ? k.Seconds.ToString(CultureInfo.InvariantCulture) : (k.Seconds % 60).ToString("00", CultureInfo.InvariantCulture))));
        spriteBatch.DrawOutlinedString(font, state, new Vector2(panel.X + 14f, panel.Y + 40f), UiPalette.TextPrimary, outline, 1, UiMetrics.BodyScale);
        RectangleF leave = LeaveButton(viewportWidth, top);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get(askingToLeave ? "tower.leave_confirm" : "tower.leave"), in leave, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
    }
}
