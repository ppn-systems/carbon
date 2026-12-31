// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Carbon.Combat.War;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Status;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social.GuildWars;

/// <summary>
/// The guild war panel at the top centre (ADR-097): the opponent and the clock, on the field also the score and the three
/// flags, and one button (sign up, or leave); an open challenge against the guild has two (accept, decline). A flag is told apart by shape and word as well as by colour: a square is
/// ours, a triangle the enemy's, a ring nobody's. A downed fighter sees the respawn wait large.
/// </summary>
internal sealed class GuildWarWidget
{
    private const float Width = 440f;
    private const float ShortHeight = 62f;
    private const float FieldHeight = 96f;
    private const float ButtonWidth = 128f;
    private const float ButtonHeight = 22f;
    private const float ButtonGap = 8f;
    private const float FlagSpacing = 76f;
    private const float RenownLineH = 20f;

    private static readonly ColorRgba s_neutral = new(203, 213, 225, 255);
    private static readonly ColorRgba s_gold = new(250, 204, 21, 255);

    // Texts built once each, or once per server message: the frame path does not allocate in steady state.
    private static readonly string?[] s_scores = new string?[1000];
    private GuildWarView? _textFor;
    private int _textVersion;
    private string _title = string.Empty;
    private string _counts = string.Empty;
    private string _renown = string.Empty;

    /// <summary>Gets the panel.</summary>
    public static RectangleF Rect(int viewportWidth, GuildWarView war)
    {
        ArgumentNullException.ThrowIfNull(war);
        float height = war.Phase is GuildWarPhase.Deploying or GuildWarPhase.Fighting or GuildWarPhase.Ended ? FieldHeight : ShortHeight;
        return new RectangleF(MathF.Floor((viewportWidth - Width) * 0.5f), HudColumnLayout.TopMargin, Width, height);
    }

    /// <summary>Whether <paramref name="point"/> is on the panel, which is drawn while there is a war.</summary>
    public static bool Covers([NotNullWhen(true)] GuildWarView? war, int viewportWidth, Vector2 point) =>
        war is not null && Rect(viewportWidth, war).Contains(point);

    /// <summary>Gets the panel's place in the top stack, the renown line under an ended war included.</summary>
    public static TopCard CardOf(GuildWarView war) => new(
        Width, Rect(0, war).Height + (war.Phase == GuildWarPhase.Ended && war.Renown > 0 ? RenownLineH : 0f));

    /// <summary>Gets the button of <paramref name="war"/>, or <see langword="null"/> when there is none.</summary>
    public static GuildWarButton? Button(GuildWarView war)
    {
        ArgumentNullException.ThrowIfNull(war);
        return war.Phase switch
        {
            GuildWarPhase.SignUp => war.SignedUp ? GuildWarButton.Leave : GuildWarButton.SignUp,
            GuildWarPhase.Deploying or GuildWarPhase.Fighting => war.SignedUp ? GuildWarButton.Leave : null,
            // The challengers may take theirs back: Decline from their side (the server checks the rank).
            GuildWarPhase.Challenged => war.Incoming ? GuildWarButton.Accept : GuildWarButton.Decline,
            GuildWarPhase.None or GuildWarPhase.Ended or _ => null,
        };
    }

    /// <summary>Gets the second button, or <see langword="null"/> when there is one button or none.</summary>
    public static GuildWarButton? SecondButton(GuildWarView war) =>
        Button(war) == GuildWarButton.Accept ? GuildWarButton.Decline : null;

    /// <summary>Gets what the button does; <see cref="GuildWarAction.None"/> when there is none.</summary>
    public static GuildWarAction ButtonAction(GuildWarView war) => Button(war)?.Action ?? GuildWarAction.None;

    /// <summary>Gets what the second button does; <see cref="GuildWarAction.None"/> when there is one button or none.</summary>
    public static GuildWarAction SecondButtonAction(GuildWarView war) => SecondButton(war)?.Action ?? GuildWarAction.None;

    /// <summary>Gets the button.</summary>
    public static RectangleF ButtonRect(int viewportWidth, GuildWarView war)
    {
        RectangleF r = Rect(viewportWidth, war);
        float shift = SecondButtonAction(war) == GuildWarAction.None ? 0f : (ButtonWidth + ButtonGap) * 0.5f;
        return new RectangleF(MathF.Floor(r.X + ((r.Width - ButtonWidth) * 0.5f) - shift), r.Bottom - ButtonHeight - 6f, ButtonWidth, ButtonHeight);
    }

    /// <summary>Gets the second button, right of the first.</summary>
    public static RectangleF SecondButtonRect(int viewportWidth, GuildWarView war)
    {
        RectangleF first = ButtonRect(viewportWidth, war);
        return new RectangleF(first.Right + ButtonGap, first.Y, first.Width, first.Height);
    }

    /// <summary>Draws the frames.</summary>
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, int viewportWidth, GuildWarView war, Vector2? mouse)
    {
        ArgumentNullException.ThrowIfNull(war);
        RectangleF panel = Rect(viewportWidth, war);
        HudPlate.Draw(spriteBatch, skin, in panel, edge: GuildWarSides.Leading(war));
        GuildWarAction action = ButtonAction(war);
        if (action == GuildWarAction.None)
        {
            return;
        }

        RectangleF button = ButtonRect(viewportWidth, war);
        UiButton.Draw(spriteBatch, skin, in button, ButtonKind(action), UiButton.Resolve(in button, mouse, pointerDown: false));
        GuildWarAction second = SecondButtonAction(war);
        if (second != GuildWarAction.None)
        {
            RectangleF other = SecondButtonRect(viewportWidth, war);
            UiButton.Draw(spriteBatch, skin, in other, ButtonKind(second), UiButton.Resolve(in other, mouse, pointerDown: false));
        }
    }

    private static UiButtonKind ButtonKind(GuildWarAction action) =>
        action is GuildWarAction.Leave or GuildWarAction.Decline ? UiButtonKind.Danger : UiButtonKind.Primary;

    /// <summary>Gets the localization key of the button that does <paramref name="action"/>.</summary>
    public static string ButtonKey(GuildWarAction action, GuildWarView war)
    {
        ArgumentNullException.ThrowIfNull(war);
        if (action == GuildWarAction.Decline && !war.Incoming)
        {
            return "guild_war.withdraw";
        }

        if (action is GuildWarAction.Accept or GuildWarAction.Decline)
        {
            return action == GuildWarAction.Accept ? "chat.offer.accept" : "chat.offer.decline";
        }

        return action == GuildWarAction.Leave ? "guild_war.leave" : "guild_war.sign_up";
    }

    /// <summary>Draws the flags.</summary>
    public static void DrawGeometry(GeometryBatch batch, int viewportWidth, GuildWarView war)
    {
        ArgumentNullException.ThrowIfNull(war);
        if (war.Phase is not (GuildWarPhase.Deploying or GuildWarPhase.Fighting or GuildWarPhase.Ended))
        {
            return;
        }

        RectangleF r = Rect(viewportWidth, war);
        float centre = r.X + (r.Width * 0.5f);
        DrawFlag(batch, new Vector2(centre - FlagSpacing, r.Y + 36f), war.NorthFlag);
        DrawFlag(batch, new Vector2(centre, r.Y + 36f), war.CentreFlag);
        DrawFlag(batch, new Vector2(centre + FlagSpacing, r.Y + 36f), war.SouthFlag);
    }

    /// <summary>Draws the title, clock, score, flag words, button label, respawn wait and result.</summary>
    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        int viewportWidth,
        int viewportHeight,
        GuildWarView war,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(war);
        this.Refresh(war);
        RectangleF r = Rect(viewportWidth, war);
        float centre = r.X + (r.Width * 0.5f);
        ColorRgba outline = UiPalette.TextOutline;
        DrawCentred(spriteBatch, font, this._title, centre, r.Y + 6f, UiPalette.TextWarm, 0.9f);
        if (war.Phase != GuildWarPhase.Ended)
        {
            string clock = MatchClock.Format(war.EndsAt - now);
            float width = font.MeasureString(clock, TextLayoutOptions.Default).Width * 0.9f;
            spriteBatch.DrawOutlinedString(font, clock, new Vector2(r.Right - width - 10f, r.Y + 6f), UiPalette.TextPrimary, outline, 0.9f);
        }

        if (war.Phase is GuildWarPhase.Deploying or GuildWarPhase.Fighting or GuildWarPhase.Ended)
        {
            DrawCentred(spriteBatch, font, GameText.Get("guild_war.ours"), r.X + 46f, r.Y + 26f, GuildWarSides.Own, 0.85f);
            DrawCentred(spriteBatch, font, Score(war.OwnScore), r.X + 46f, r.Y + 42f, GuildWarSides.Own, 1.3f);
            DrawCentred(spriteBatch, font, GameText.Get("guild_war.theirs"), r.Right - 46f, r.Y + 26f, GuildWarSides.Enemy, 0.85f);
            DrawCentred(spriteBatch, font, Score(war.EnemyScore), r.Right - 46f, r.Y + 42f, GuildWarSides.Enemy, 1.3f);
            DrawFlagWord(spriteBatch, font, "guild_war.flag.north", war.NorthFlag, centre - FlagSpacing, r.Y + 46f);
            DrawFlagWord(spriteBatch, font, "guild_war.flag.centre", war.CentreFlag, centre, r.Y + 46f);
            DrawFlagWord(spriteBatch, font, "guild_war.flag.south", war.SouthFlag, centre + FlagSpacing, r.Y + 46f);
        }
        else if (SecondButtonAction(war) == GuildWarAction.None)
        {
            // An open challenge has no fighters yet, and its two buttons take this line.
            DrawCentred(spriteBatch, font, this._counts, centre, r.Y + 23f, UiPalette.TextMuted, 0.8f);
        }

        GuildWarAction action = ButtonAction(war);
        if (action != GuildWarAction.None)
        {
            RectangleF button = ButtonRect(viewportWidth, war);
            UiButton.DrawLabel(spriteBatch, font, GameText.Get(ButtonKey(action, war)), in button, UiButtonState.Normal, 0.85f);
            GuildWarAction second = SecondButtonAction(war);
            if (second != GuildWarAction.None)
            {
                RectangleF other = SecondButtonRect(viewportWidth, war);
                UiButton.DrawLabel(spriteBatch, font, GameText.Get(ButtonKey(second, war)), in other, UiButtonState.Normal, 0.85f);
            }
        }

        if (war.Phase == GuildWarPhase.Ended)
        {
            DrawCentred(spriteBatch, font, GameText.Get(ResultKey(war.Result)), centre, r.Y + 74f, s_gold, 1f);
            if (war.Renown > 0)
            {
                DrawCentred(spriteBatch, font, this._renown, centre, r.Bottom + 4f, s_gold, 0.9f);
            }
        }
        else if (war.RespawnAt is { } respawn && respawn > now)
        {
            float x = viewportWidth * 0.5f;
            DrawCentred(spriteBatch, font, GameText.Get("guild_war.respawn"), x, viewportHeight * 0.3f, GuildWarSides.Enemy, 1.4f);
            DrawCentred(spriteBatch, font, MatchClock.Format(respawn - now), x, (viewportHeight * 0.3f) + 26f, GuildWarSides.Enemy, 2.4f);
        }
    }

    /// <summary>Gets the localization key of a war's end or refusal.</summary>
    public static string ResultKey(GuildWarResult result) => result switch
    {
        GuildWarResult.Victory => "guild_war.result.victory",
        GuildWarResult.Defeat => "guild_war.result.defeat",
        GuildWarResult.Draw => "guild_war.result.draw",
        GuildWarResult.Cancelled => "guild_war.result.cancelled",
        GuildWarResult.Declined => "guild_war.result.declined",
        GuildWarResult.Expired => "guild_war.result.expired",
        GuildWarResult.NotEnough => "guild_war.result.not_enough",
        GuildWarResult.NoGuild => "guild_war.result.no_guild",
        GuildWarResult.NotOfficer => "guild_war.result.not_officer",
        GuildWarResult.OpponentOffline => "guild_war.result.opponent_offline",
        GuildWarResult.Busy => "guild_war.result.busy",
        GuildWarResult.NoArena => "guild_war.result.no_arena",
        GuildWarResult.TooNew => "guild_war.result.too_new",
        GuildWarResult.TeamFull => "guild_war.result.team_full",
        GuildWarResult.None or GuildWarResult.NotFound or _ => "guild_war.result.not_found",
    };

    private void Refresh(GuildWarView war)
    {
        int version = GameText.Current.Version;
        if (ReferenceEquals(this._textFor, war) && this._textVersion == version)
        {
            return;
        }

        this._textFor = war;
        this._textVersion = version;
        string key = war.Phase switch
        {
            GuildWarPhase.Challenged => war.Incoming ? "guild_war.challenged_in" : "guild_war.challenged_out",
            GuildWarPhase.SignUp => "guild_war.signup",
            GuildWarPhase.Deploying => "guild_war.deploying",
            GuildWarPhase.None or GuildWarPhase.Fighting or GuildWarPhase.Ended or _ => "guild_war.fighting",
        };
        this._title = GameText.Format(key, new TextArg("name", war.OpponentName), new TextArg("tag", war.OpponentTag));
        this._counts = GameText.Format("guild_war.counts", new TextArg("own", war.OwnCount), new TextArg("enemy", war.EnemyCount));
        this._renown = GameText.Format("guild_war.renown", new TextArg("renown", war.Renown));
    }

    // Below a thousand a number has no mark, so one string serves every language.
    private static string Score(int score)
    {
        int index = Math.Clamp(score, 0, s_scores.Length - 1);
        return s_scores[index] ??= GameText.Numbers.Quantity(index);
    }

    private static void DrawFlag(GeometryBatch batch, Vector2 at, GuildWarFlagOwner owner)
    {
        switch (owner)
        {
            case GuildWarFlagOwner.Own:
                batch.FillRectangle(new RectangleF(at.X - 7f, at.Y - 7f, 14f, 14f), GuildWarSides.Own);
                break;
            case GuildWarFlagOwner.Enemy:
                batch.FillTriangle(new Vector2(at.X, at.Y - 9f), new Vector2(at.X + 9f, at.Y + 7f), new Vector2(at.X - 9f, at.Y + 7f), GuildWarSides.Enemy);
                break;
            case GuildWarFlagOwner.Neutral:
            default:
                batch.DrawCircle(at, 7f, s_neutral, 20, 2f);
                break;
        }
    }

    private static void DrawFlagWord(SpriteBatch spriteBatch, BitmapFont font, string key, GuildWarFlagOwner owner, float x, float y)
    {
        ColorRgba color = owner == GuildWarFlagOwner.Own ? GuildWarSides.Own : owner == GuildWarFlagOwner.Enemy ? GuildWarSides.Enemy : s_neutral;
        DrawCentred(spriteBatch, font, GameText.Get(key), x, y, color, 0.75f);
    }

    private static void DrawCentred(SpriteBatch spriteBatch, BitmapFont font, string text, float x, float y, ColorRgba color, float scale)
    {
        float width = font.MeasureString(text, TextLayoutOptions.Default).Width * scale;
        spriteBatch.DrawOutlinedString(font, text, new Vector2(MathF.Floor(x - (width * 0.5f)), MathF.Floor(y)), color, UiPalette.TextOutline, scale);
    }
}
