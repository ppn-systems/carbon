// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Text;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Rift;

namespace Carbon.Desktop.Hud.Activities.Rift;

/// <summary>
/// The run display in a rift (ADR-106 D3), shaped by <see cref="RiftRunCardLayout"/>: room, monsters left and clock on one
/// line, then the members who are down or away, and in the open card both rules and the button that leaves. It sits at the
/// top centre, under the target frame, where the tower's sits.
/// </summary>
internal sealed class RiftRunWidget
{
    private const float Pad = 12f;

    private readonly CachedLabel<(int Tier, int Room, int Version)> _room = new();
    private readonly CachedLabel<(int Room, int Monsters, int Seconds, int Version)> _clock = new();
    private readonly CachedLabel<(string First, string Second)> _rules = new();
    private readonly CachedLabel<(int Down, int Away, string A, string B, string C, string D, int Version)> _fallen = new();

    /// <summary>Gets the card's place in the top stack while <paramref name="view"/> runs.</summary>
    public static TopCard CardOf(in RiftView view, bool open) =>
        view.IsRunning ? new TopCard(RiftRunCardLayout.Width, RiftRunCardLayout.Panel(0, in view, open, 0f).Height) : default;

    /// <summary>The words for the monsters left and the clock, or with none left what was just cleared.</summary>
    public static string ClockKey(int room, int monstersLeft) =>
        monstersLeft > 0 ? "rift.run.clock" : room >= RiftRules.Rooms ? "rift.run.rift_cleared" : "rift.run.room_cleared";

    public static void DrawSkin(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, in RiftView view, int viewportWidth, Vector2? mouse, bool pointerDown, bool open, float top)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(skin);
        if (!view.IsRunning)
        {
            return;
        }

        RectangleF panel = RiftRunCardLayout.Panel(viewportWidth, in view, open, top);
        HudPlate.Draw(spriteBatch, skin, in panel);
        if (open)
        {
            RectangleF leave = RiftRunCardLayout.LeaveButton(in panel);
            UiButton.Draw(spriteBatch, skin, in leave, UiButtonKind.Danger, UiButton.Resolve(in leave, mouse, pointerDown));
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RiftView view, int viewportWidth, bool open, bool askingToLeave, float top)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        if (!view.IsRunning)
        {
            return;
        }

        ColorRgba outline = UiPalette.TextOutline;
        int version = GameText.Current.Version;
        RectangleF panel = RiftRunCardLayout.Panel(viewportWidth, in view, open, top);
        string room = _room.Get(
            (view.Tier, view.Room, version),
            static k => GameText.Format(
                k.Room >= RiftRules.Rooms ? "rift.run.boss" : "rift.run.room",
                new TextArg("tier", k.Tier),
                new TextArg("room", k.Room),
                new TextArg("rooms", RiftRules.Rooms)));
        string clock = _clock.Get(
            (view.Room, view.MonstersLeft, view.SecondsLeft, version),
            static k => GameText.Format(
                ClockKey(k.Room, k.Monsters),
                new TextArg("count", k.Monsters),
                new TextArg("minutes", k.Seconds / 60),
                new TextArg("seconds", DurationTextFormatter.ClockPart(k.Seconds % 60))));
        float clockWidth = font.MeasureString(clock, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, room, new Vector2(panel.X + Pad, panel.Y + 9f), RiftRunCardLayout.Width - (Pad * 3f) - clockWidth, UiPalette.TextWarm, outline, UiMetrics.CaptionScale);
        spriteBatch.DrawOutlinedString(
            font, clock, new Vector2(MathF.Floor(panel.Right - Pad - clockWidth), panel.Y + 9f), UiPalette.TextPrimary, outline, UiMetrics.CaptionScale);

        float y = panel.Y + RiftRunCardLayout.LineHeight - 4f;
        if (RiftRunCardLayout.FallenMask(in view) != 0)
        {
            string fallen = _fallen.Get(
                (view.DownMask, view.AwayMask, view.Member(0), view.Member(1), view.Member(2), view.Member(3), version),
                static k => FallenLine(k.Down, k.Away, [k.A, k.B, k.C, k.D]));
            UiText.DrawTruncatedOutlinedString(
                spriteBatch, font, fallen, new Vector2(panel.X + Pad, y), RiftRunCardLayout.Width - (Pad * 2f), UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
            y += RiftRunCardLayout.FallenHeight;
        }

        if (!open)
        {
            return;
        }

        string rules = _rules.Get(
            (RiftText.Name(view.FirstModifier), RiftText.Name(view.SecondModifier)),
            static k => k.First + " · " + k.Second);
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, rules, new Vector2(panel.X + Pad, y), RiftRunCardLayout.Width - (Pad * 2f), UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
        RectangleF leave = RiftRunCardLayout.LeaveButton(in panel);
        UiText.DrawCenteredText(spriteBatch, font, GameText.Get(askingToLeave ? "rift.leave_confirm" : "rift.leave"), in leave, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
    }

    private static string FallenLine(int down, int away, ReadOnlySpan<string> names)
    {
        StringBuilder line = new();
        for (int i = 0; i < names.Length; i++)
        {
            bool gone = (away & (1 << i)) != 0;
            if ((!gone && (down & (1 << i)) == 0) || string.IsNullOrEmpty(names[i]))
            {
                continue;
            }

            _ = line.Append(line.Length == 0 ? string.Empty : "   ")
                .Append(GameText.Format(gone ? "rift.member.away" : "rift.member.down", new TextArg("name", names[i])));
        }

        return line.ToString();
    }
}
