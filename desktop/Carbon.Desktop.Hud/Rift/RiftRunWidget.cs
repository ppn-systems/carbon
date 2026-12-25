// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Rift;

namespace Carbon.Desktop.Hud.Rift;

/// <summary>
/// The run display in a rift (ADR-106 D3): room, clock, both rules, the members who are down or away (the party frame
/// shows the rest) and the button that leaves. It sits at the
/// top centre, under the target frame, where the tower's sits.
/// </summary>
internal sealed class RiftRunWidget
{
    private const float PanelW = 360f;
    private const float HeadH = 80f;
    private const float RowH = 18f;
    private const float DownedLineH = 36f;

    private readonly CachedLabel<(int Tier, int Room, int Version)> _room = new();
    private readonly CachedLabel<(int Room, int Monsters, int Seconds, int Version)> _clock = new();
    private readonly CachedLabel<(string First, string Second)> _rules = new();
    private readonly CachedLabel<(string Name, int State, int Version)>[] _members = CachedLabel<(string Name, int State, int Version)>.Rows(RiftRules.MaxMembers);
    private readonly CachedLabel<(int Seconds, int Version)> _respawn = new();

    public static RectangleF Panel(int viewportWidth, int rows, float top = HudTopStack.InstanceTop) =>
        new(MathF.Round((viewportWidth - PanelW) * 0.5f), top, PanelW, HeadH + (Math.Min(rows, RiftRules.MaxMembers) * RowH) + 8f);

    /// <summary>The rows under the rules: one for each member who is down or away.</summary>
    public static int Rows(in RiftView view)
    {
        int shown = (view.DownMask | view.AwayMask) & ((1 << Math.Min((int)view.MemberCount, RiftRules.MaxMembers)) - 1);
        return BitOperations.PopCount((uint)shown);
    }

    /// <summary>Gets the display's place in the top stack while <paramref name="view"/> runs, the respawn line included.</summary>
    public static TopCard CardOf(in RiftView view) =>
        view.IsRunning ? new TopCard(PanelW, Panel(0, Rows(in view)).Height + DownedLineH) : default;

    /// <summary>The line under the room: the monsters left, or with none left what was just cleared.</summary>
    public static string ClockKey(int room, int monstersLeft) =>
        monstersLeft > 0 ? "rift.run.clock" : room >= RiftRules.Rooms ? "rift.run.rift_cleared" : "rift.run.room_cleared";

    public static RectangleF LeaveButton(int viewportWidth, float top = HudTopStack.InstanceTop)
    {
        RectangleF panel = Panel(viewportWidth, 0, top);
        return new RectangleF(panel.X + PanelW - 96f, panel.Y + 8f, 88f, 26f);
    }

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RiftView view, int viewportWidth, Vector2? mouse, bool pointerDown, float top = HudTopStack.InstanceTop)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(skin);
        if (!view.IsRunning)
        {
            return;
        }

        RectangleF panel = Panel(viewportWidth, Rows(in view), top);
        skin.DrawFill(spriteBatch, in panel, UiPalette.GlassWindow);
        skin.DrawOutline(spriteBatch, in panel, UiPalette.Hairline);
        RectangleF leave = LeaveButton(viewportWidth, top);
        UiButton.Draw(spriteBatch, skin, in leave, UiButtonKind.Danger, UiButton.Resolve(in leave, mouse, pointerDown));
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RiftView view, int viewportWidth, bool askingToLeave = false, float top = HudTopStack.InstanceTop)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        if (!view.IsRunning)
        {
            return;
        }

        ColorRgba outline = UiPalette.TextOutline;
        int version = GameText.Current.Version;
        RectangleF panel = Panel(viewportWidth, Rows(in view), top);
        string room = _room.Get(
            (view.Tier, view.Room, version),
            static k => GameText.Format(
                k.Room >= RiftRules.Rooms ? "rift.run.boss" : "rift.run.room",
                new TextArg("tier", k.Tier),
                new TextArg("room", k.Room),
                new TextArg("rooms", RiftRules.Rooms)));
        spriteBatch.DrawOutlinedString(font, room, new Vector2(panel.X + 14f, panel.Y + 10f), UiPalette.TextWarm, outline, 1, UiMetrics.TitleScale);
        string clock = _clock.Get(
            (view.Room, view.MonstersLeft, view.SecondsLeft, version),
            static k => GameText.Format(
                ClockKey(k.Room, k.Monsters),
                new TextArg("count", k.Monsters),
                new TextArg("minutes", k.Seconds / 60),
                new TextArg("seconds", (k.Seconds % 60).ToString("00", CultureInfo.InvariantCulture))));
        spriteBatch.DrawOutlinedString(font, clock, new Vector2(panel.X + 14f, panel.Y + 38f), UiPalette.TextPrimary, outline, 1, UiMetrics.BodyScale);
        string rules = _rules.Get(
            (RiftText.Name(view.FirstModifier), RiftText.Name(view.SecondModifier)),
            static k => k.First + " · " + k.Second);
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, rules, new Vector2(panel.X + 14f, panel.Y + 60f), PanelW - 28f, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);

        int row = 0;
        for (int i = 0; i < view.MemberCount && i < RiftRules.MaxMembers; i++)
        {
            int state = (view.AwayMask & (1 << i)) != 0 ? 2 : (view.DownMask & (1 << i)) != 0 ? 1 : 0;
            if (state == 0)
            {
                continue;
            }

            string line = _members[i].Get(
                (view.Member(i), state, version),
                static k => GameText.Format(k.State == 1 ? "rift.member.down" : "rift.member.away", new TextArg("name", k.Name)));
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, line, new Vector2(panel.X + 14f, panel.Y + HeadH + (row++ * RowH)), PanelW - 28f, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
        }

        RectangleF leave = LeaveButton(viewportWidth, top);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get(askingToLeave ? "rift.leave_confirm" : "rift.leave"), in leave, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        if (view.RespawnSeconds > 0)
        {
            string respawn = _respawn.Get((view.RespawnSeconds, version), static k => GameText.Format("rift.run.respawn", new TextArg("seconds", k.Seconds)));
            RectangleF below = new(panel.X, panel.Y + panel.Height + 8f, PanelW, 28f);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, respawn, in below, UiPalette.TextWarm, outline, UiMetrics.TitleScale);
        }
    }
}
