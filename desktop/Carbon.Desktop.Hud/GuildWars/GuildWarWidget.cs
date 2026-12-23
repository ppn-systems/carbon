// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.GuildWars;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.GuildWars;

/// <summary>
/// The guild war panel at the top centre (ADR-097): the opponent and the clock, on the field also the score and the three
/// flags, and one button (sign up, or leave). A flag is told apart by shape and word as well as by colour: a square is
/// ours, a triangle the enemy's, a ring nobody's. A downed fighter sees the respawn wait large.
/// </summary>
internal static class GuildWarWidget
{
    private const float Width = 440f;
    private const float ShortHeight = 62f;
    private const float FieldHeight = 96f;
    private const float ButtonWidth = 128f;
    private const float ButtonHeight = 22f;
    private const float FlagSpacing = 76f;

    private static readonly ColorRgba s_own = new(96, 165, 250, 255);
    private static readonly ColorRgba s_enemy = new(248, 113, 113, 255);
    private static readonly ColorRgba s_neutral = new(203, 213, 225, 255);
    private static readonly ColorRgba s_gold = new(250, 204, 21, 255);

    // Texts built once each, or once per server message: the frame path does not allocate in steady state.
    private static readonly string?[] s_clock = new string?[901];
    private static readonly string?[] s_scores = new string?[1024];
    private static GuildWarView? s_textFor;
    private static int s_textVersion;
    private static string s_title = string.Empty;
    private static string s_counts = string.Empty;
    private static string s_renown = string.Empty;

    /// <summary>Gets the panel.</summary>
    public static RectangleF Rect(int viewportWidth, GuildWarView war)
    {
        ArgumentNullException.ThrowIfNull(war);
        float height = war.Phase is GuildWarPhase.Deploying or GuildWarPhase.Fighting or GuildWarPhase.Ended ? FieldHeight : ShortHeight;
        return new RectangleF(MathF.Floor((viewportWidth - Width) * 0.5f), HudLayout.TopMargin, Width, height);
    }

    /// <summary>Gets what the button does; <see cref="GuildWarAction.None"/> when there is none.</summary>
    public static GuildWarAction ButtonAction(GuildWarView war)
    {
        ArgumentNullException.ThrowIfNull(war);
        return war.Phase switch
        {
            GuildWarPhase.SignUp => war.SignedUp ? GuildWarAction.Leave : GuildWarAction.SignUp,
            GuildWarPhase.Deploying or GuildWarPhase.Fighting => war.SignedUp ? GuildWarAction.Leave : GuildWarAction.None,
            GuildWarPhase.None or GuildWarPhase.Challenged or GuildWarPhase.Ended or _ => GuildWarAction.None,
        };
    }

    /// <summary>Gets the button.</summary>
    public static RectangleF ButtonRect(int viewportWidth, GuildWarView war)
    {
        RectangleF r = Rect(viewportWidth, war);
        return new RectangleF(MathF.Floor(r.X + ((r.Width - ButtonWidth) * 0.5f)), r.Bottom - ButtonHeight - 6f, ButtonWidth, ButtonHeight);
    }

    /// <summary>Gets <paramref name="time"/> as <c>m:ss</c>, rounded up.</summary>
    public static string Clock(TimeSpan time)
    {
        int seconds = Math.Clamp((int)Math.Ceiling(time.TotalSeconds), 0, s_clock.Length - 1);
        return s_clock[seconds] ??= string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
    }

    /// <summary>Draws the frames.</summary>
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, int viewportWidth, GuildWarView war, Vector2? mouse)
    {
        ArgumentNullException.ThrowIfNull(war);
        skin.DrawPanel(spriteBatch, UiPanelStyle.OrnateHighlight, Rect(viewportWidth, war), UiPalette.WindowFill, UiPalette.BorderActive);
        GuildWarAction action = ButtonAction(war);
        if (action == GuildWarAction.None)
        {
            return;
        }

        RectangleF button = ButtonRect(viewportWidth, war);
        bool hover = mouse.HasValue && button.Contains(mouse.Value);
        if (action == GuildWarAction.Leave)
        {
            skin.DrawButton(spriteBatch, in button, hover ? new ColorRgba(158, 46, 52, 245) : UiPalette.DangerFill, UiPalette.DangerBorder);
        }
        else
        {
            skin.DrawButton(spriteBatch, in button, hover ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill, UiPalette.ConfirmBorder);
        }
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
    public static void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        int viewportWidth,
        int viewportHeight,
        GuildWarView war,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(war);
        Refresh(war);
        RectangleF r = Rect(viewportWidth, war);
        float centre = r.X + (r.Width * 0.5f);
        ColorRgba outline = UiPalette.TextOutline;
        DrawCentred(spriteBatch, font, s_title, centre, r.Y + 6f, UiPalette.TextWarm, 0.9f);
        if (war.Phase != GuildWarPhase.Ended)
        {
            string clock = Clock(war.EndsAt - now);
            float width = font.MeasureString(clock, TextLayoutOptions.Default).Width * 0.9f;
            spriteBatch.DrawOutlinedString(font, clock, new Vector2(r.Right - width - 10f, r.Y + 6f), UiPalette.TextPrimary, outline, 1, 0.9f);
        }

        if (war.Phase is GuildWarPhase.Deploying or GuildWarPhase.Fighting or GuildWarPhase.Ended)
        {
            DrawCentred(spriteBatch, font, GameText.Get("guild_war.ours"), r.X + 46f, r.Y + 26f, s_own, 0.85f);
            DrawCentred(spriteBatch, font, Score(war.OwnScore), r.X + 46f, r.Y + 42f, s_own, 1.3f);
            DrawCentred(spriteBatch, font, GameText.Get("guild_war.theirs"), r.Right - 46f, r.Y + 26f, s_enemy, 0.85f);
            DrawCentred(spriteBatch, font, Score(war.EnemyScore), r.Right - 46f, r.Y + 42f, s_enemy, 1.3f);
            DrawFlagWord(spriteBatch, font, "guild_war.flag.north", war.NorthFlag, centre - FlagSpacing, r.Y + 46f);
            DrawFlagWord(spriteBatch, font, "guild_war.flag.centre", war.CentreFlag, centre, r.Y + 46f);
            DrawFlagWord(spriteBatch, font, "guild_war.flag.south", war.SouthFlag, centre + FlagSpacing, r.Y + 46f);
        }
        else
        {
            DrawCentred(spriteBatch, font, s_counts, centre, r.Y + 23f, UiPalette.TextMuted, 0.8f);
        }

        GuildWarAction action = ButtonAction(war);
        if (action != GuildWarAction.None)
        {
            RectangleF button = ButtonRect(viewportWidth, war);
            DrawCentred(spriteBatch, font, GameText.Get(action == GuildWarAction.Leave ? "guild_war.leave" : "guild_war.sign_up"), centre, button.Y + 3f, UiPalette.TextPrimary, 0.85f);
        }

        if (war.Phase == GuildWarPhase.Ended)
        {
            DrawCentred(spriteBatch, font, GameText.Get(ResultKey(war.Result)), centre, r.Y + 74f, s_gold, 1f);
            if (war.Renown > 0)
            {
                DrawCentred(spriteBatch, font, s_renown, centre, r.Bottom + 4f, s_gold, 0.9f);
            }
        }
        else if (war.RespawnAt is { } respawn && respawn > now)
        {
            float x = viewportWidth * 0.5f;
            DrawCentred(spriteBatch, font, GameText.Get("guild_war.respawn"), x, viewportHeight * 0.3f, s_enemy, 1.4f);
            DrawCentred(spriteBatch, font, Clock(respawn - now), x, (viewportHeight * 0.3f) + 26f, s_enemy, 2.4f);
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

    private static void Refresh(GuildWarView war)
    {
        int version = GameText.Current.Version;
        if (ReferenceEquals(s_textFor, war) && s_textVersion == version)
        {
            return;
        }

        s_textFor = war;
        s_textVersion = version;
        string key = war.Phase switch
        {
            GuildWarPhase.Challenged => war.Incoming ? "guild_war.challenged_in" : "guild_war.challenged_out",
            GuildWarPhase.SignUp => "guild_war.signup",
            GuildWarPhase.Deploying => "guild_war.deploying",
            GuildWarPhase.None or GuildWarPhase.Fighting or GuildWarPhase.Ended or _ => "guild_war.fighting",
        };
        s_title = GameText.Format(key, new TextArg("name", war.OpponentName), new TextArg("tag", war.OpponentTag));
        s_counts = GameText.Format("guild_war.counts", new TextArg("own", war.OwnCount), new TextArg("enemy", war.EnemyCount));
        s_renown = GameText.Format("guild_war.renown", new TextArg("renown", war.Renown));
    }

    private static string Score(int score)
    {
        int index = Math.Clamp(score, 0, s_scores.Length - 1);
        return s_scores[index] ??= index.ToString(CultureInfo.InvariantCulture);
    }

    private static void DrawFlag(GeometryBatch batch, Vector2 at, GuildWarFlagOwner owner)
    {
        switch (owner)
        {
            case GuildWarFlagOwner.Own:
                batch.FillRectangle(new RectangleF(at.X - 7f, at.Y - 7f, 14f, 14f), s_own);
                break;
            case GuildWarFlagOwner.Enemy:
                batch.FillTriangle(new Vector2(at.X, at.Y - 9f), new Vector2(at.X + 9f, at.Y + 7f), new Vector2(at.X - 9f, at.Y + 7f), s_enemy);
                break;
            case GuildWarFlagOwner.Neutral:
            default:
                batch.DrawCircle(at, 7f, s_neutral, 20, 2f);
                break;
        }
    }

    private static void DrawFlagWord(SpriteBatch spriteBatch, BitmapFont font, string key, GuildWarFlagOwner owner, float x, float y)
    {
        ColorRgba color = owner == GuildWarFlagOwner.Own ? s_own : owner == GuildWarFlagOwner.Enemy ? s_enemy : s_neutral;
        DrawCentred(spriteBatch, font, GameText.Get(key), x, y, color, 0.75f);
    }

    private static void DrawCentred(SpriteBatch spriteBatch, BitmapFont font, string text, float x, float y, ColorRgba color, float scale)
    {
        float width = font.MeasureString(text, TextLayoutOptions.Default).Width * scale;
        spriteBatch.DrawOutlinedString(font, text, new Vector2(MathF.Floor(x - (width * 0.5f)), MathF.Floor(y)), color, UiPalette.TextOutline, 1, scale);
    }
}
