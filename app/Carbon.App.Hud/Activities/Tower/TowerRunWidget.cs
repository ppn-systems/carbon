// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Input;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Banners;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Toasts;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Activities.Tower;

/// <summary>
/// The run display in the arena (ADR-225): the floor, the monsters left, the time with a bar that empties and turns red in
/// the last seconds, and beside them the buttons that give the run up and, in a rest, start the next floor. It sits at the
/// top centre, under the target frame.
/// </summary>
internal sealed class TowerRunWidget
{
    /// <summary>Seconds left on a floor from which the time shows red.</summary>
    public const int HurrySeconds = 30;

    public const float PanelW = 420f;
    public const float PanelH = 96f;

    private const float Pad = 14f;
    private const float ButtonW = 140f;
    private const float ButtonH = 28f;
    private const float ButtonInset = 8f;
    private const float ButtonGap = 20f;
    private const float BarH = 10f;
    private const float TimeW = 44f;

    private readonly CachedLabel<(int Floor, int Version)> _floor = new();
    private readonly CachedLabel<(TowerPhase Phase, int Value, int Version)> _state = new();
    private readonly CachedLabel<(int Seconds, int Version)> _time = new();

    public static RectangleF Panel(int viewportWidth, float top = TopCardStack.TopMargin) =>
        new(MathF.Round((viewportWidth - PanelW) * 0.5f), top, PanelW, PanelH);

    /// <summary>Gets the display's place in the top stack while <paramref name="view"/> runs, its floor banner included.</summary>
    public static TopCard CardOf(in TowerView view)
    {
        if (!view.IsRunning)
        {
            return default;
        }

        return TowerFloorBanner.Shows(in view)
            ? new TopCard(MathF.Max(PanelW, TowerFloorBanner.Width), PanelH + TowerFloorBanner.Gap + TowerFloorBanner.Height)
            : new TopCard(PanelW, PanelH);
    }

    public static RectangleF LeaveButton(int viewportWidth, float top = TopCardStack.TopMargin)
    {
        RectangleF panel = Panel(viewportWidth, top);
        return new RectangleF(panel.Right - ButtonW - ButtonInset, panel.Y + ButtonInset, ButtonW, ButtonH);
    }

    /// <summary>Gets the button that starts the next floor, under Leave; there only in a rest.</summary>
    public static RectangleF SkipButton(int viewportWidth, float top = TopCardStack.TopMargin)
    {
        RectangleF leave = LeaveButton(viewportWidth, top);
        return new RectangleF(leave.X, leave.Bottom + ButtonGap, leave.Width, leave.Height);
    }

    /// <summary>Gets the time bar, left of the buttons.</summary>
    public static RectangleF TimeBar(int viewportWidth, float top = TopCardStack.TopMargin)
    {
        RectangleF panel = Panel(viewportWidth, top);
        float right = LeaveButton(viewportWidth, top).X - Pad - TimeW;
        return new RectangleF(panel.X + Pad, panel.Y + 72f, right - panel.X - Pad, BarH);
    }

    public static bool IsHurried(in TowerView view) => view.Phase == TowerPhase.Fighting && view.SecondsLeft <= HurrySeconds;

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in TowerView view, BitmapFont font, int viewportWidth, Vector2? mouse, bool pointerDown, float top = TopCardStack.TopMargin)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        if (!view.IsRunning)
        {
            return;
        }

        RectangleF panel = Panel(viewportWidth, top);
        skin.DrawFill(spriteBatch, in panel, UiPalette.GlassWindow);
        skin.DrawOutline(spriteBatch, in panel, UiPalette.Hairline);
        float share = view.LimitSeconds == 0 ? 0f : Math.Clamp(view.SecondsLeft / (float)view.LimitSeconds, 0f, 1f);
        RectangleF bar = TimeBar(viewportWidth, top);
        UiGauge.Draw(spriteBatch, skin, in bar, share, IsHurried(in view) ? UiPalette.DangerText : UiPalette.XpFill);
        RectangleF leave = LeaveButton(viewportWidth, top);
        UiButton.Draw(spriteBatch, skin, in leave, UiButtonKind.Danger, UiButton.Resolve(in leave, mouse, pointerDown));
        if (view.Phase == TowerPhase.Break)
        {
            RectangleF skip = SkipButton(viewportWidth, top);
            UiButton.Draw(spriteBatch, skin, in skip, UiButtonKind.Primary, UiButton.Resolve(in skip, mouse, pointerDown));
            RectangleF cap = KeyCap(in skip, font);
            UiKeyCap.Draw(spriteBatch, skin, in cap);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in TowerView view, int viewportWidth, bool askingToLeave = false, float top = TopCardStack.TopMargin)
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
        RectangleF leave = LeaveButton(viewportWidth, top);
        float width = leave.X - panel.X - (Pad * 2f);
        string floor = _floor.Get((view.Floor, version), static k => GameText.Format("tower.run.floor", TextArg.Ungrouped("floor", k.Floor)));
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, floor, new Vector2(panel.X + Pad, panel.Y + 12f), width, UiPalette.TextWarm, outline, UiMetrics.TitleScale);
        bool rest = view.Phase == TowerPhase.Break;
        string state = _state.Get(
            (view.Phase, rest ? view.SecondsLeft : view.MonstersLeft, version),
            static k => k.Phase == TowerPhase.Break
                ? GameText.Format("tower.run.rest", new TextArg("seconds", k.Value))
                : GameText.Format("tower.run.monsters", new TextArg("count", k.Value)));
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, state, new Vector2(panel.X + Pad, panel.Y + 44f), width, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);

        if (!rest)
        {
            RectangleF bar = TimeBar(viewportWidth, top);
            string time = _time.Get((view.SecondsLeft, version), static k => GameText.Format(
                "tower.run.time", new TextArg("minutes", k.Seconds / 60), new TextArg("seconds", DurationTextFormatter.ClockPart(k.Seconds % 60))));
            RectangleF clock = new(bar.Right, bar.Center.Y - 9f, TimeW, 18f);
            UiText.DrawCenteredText(spriteBatch, font, time, in clock, IsHurried(in view) ? UiPalette.DangerText : UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        }

        UiText.DrawCenteredTruncatedText(
            spriteBatch, font, GameText.Get(askingToLeave ? "tower.leave_confirm" : "tower.leave"), in leave, leave.Width - 12f, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        if (!rest)
        {
            return;
        }

        RectangleF skip = SkipButton(viewportWidth, top);
        RectangleF cap = KeyCap(in skip, font);
        RectangleF label = new(skip.X + 4f, skip.Y, cap.X - skip.X - 8f, skip.Height);
        UiText.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get("tower.go_now"), in label, label.Width, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        UiKeyCap.DrawText(spriteBatch, font, GameText.KeyName(GameAction.Interact), in cap);
    }

    /// <summary>The cap of the bound interact key, at the right of the skip button.</summary>
    public static RectangleF KeyCap(in RectangleF button, BitmapFont font)
    {
        ArgumentNullException.ThrowIfNull(font);
        float width = UiKeyCap.Measure(font, GameText.KeyName(GameAction.Interact));
        return new RectangleF(button.Right - width - 8f, MathF.Floor(button.Y + ((button.Height - UiKeyCap.Height) * 0.5f)), width, UiKeyCap.Height);
    }
}
