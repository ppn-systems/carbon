// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Social.Party;

/// <summary>
/// The party frame in the left column, under the player target frame (ADR-101 D7): each member's name, realm, health, mana and
/// where it is, a leave button, and for the leader the promote and remove buttons of each other member. A dead or
/// disconnected member says so on the line of their own name, and their bars fade, so it is told by words and by shape.
/// </summary>
internal sealed class PartyFrameWidget
{
    private const float X = HudColumnLayout.EdgeMargin;
    private const float Width = HudColumnLayout.ColumnWidth;
    private const float HeaderHeight = 24f;
    private const float Foot = 4f;
    private const float Pad = 10f;
    private const float ButtonWidth = 52f;
    private const float ButtonHeight = 14f;
    private const float ButtonGap = 3f;
    private const float RealmGap = 3f;
    private const float AwayBarAlpha = 0.4f;
    // Wide enough for the longest state word of either language; a longer world name is shortened.
    internal const float MaxStatusWidth = 96f;
    private const float TileSize = 32f;

    private static readonly ColorRgba s_shade = new(255, 255, 255, 14);
    private static readonly ColorRgba s_gold = new(250, 204, 21, 255);
    private static readonly ColorRgba s_dead = new(248, 113, 113, 255);

    // Texts are built once per server message and language, so the frame path does not allocate in steady state.
    private readonly string[] _names = new string[Carbon.Contracts.Social.SocialLimits.MaxPartyMembers];
    private readonly string[] _status = new string[Carbon.Contracts.Social.SocialLimits.MaxPartyMembers];
    private readonly string[] _realms = new string[Carbon.Contracts.Social.SocialLimits.MaxPartyMembers];
    private PartyView? _textFor;
    private int _textVersion;

    /// <summary>Gets how tall the frame of <paramref name="members"/> rows is.</summary>
    public static float HeightOf(int members, float rowHeight) => HeaderHeight + (members * rowHeight) - (members > 0 ? PartyLayout.RowGap : 0f) + Foot;

    /// <summary>Gets the whole frame.</summary>
    public static RectangleF Rect(PartyView party, in PartyLayout at) => new(X, at.Top, Width, HeightOf(party.Members.Count, at.RowHeight));

    /// <summary>Whether <paramref name="point"/> is on the frame, which is drawn while there is a party.</summary>
    public static bool Covers([NotNullWhen(true)] PartyView? party, in PartyLayout at, Vector2 point) =>
        party is not null && Rect(party, in at).Contains(point);

    /// <summary>Gets the leave button.</summary>
    public static RectangleF LeaveRect(in PartyLayout at) => new(X + Width - 66f, at.Top + 3f, 60f, HeaderHeight - 6f);

    /// <summary>Gets the row of member <paramref name="index"/>.</summary>
    public static RectangleF RowRect(int index, in PartyLayout at) => new(X, at.Top + HeaderHeight + (index * at.RowHeight), Width, at.RowHeight - PartyLayout.RowGap);

    /// <summary>
    /// Gets the leader's promote button on row <paramref name="index"/>: beside the realm on a full row, so that the name's
    /// line is free for the state, and on the name's line of a compact one.
    /// </summary>
    public static RectangleF PromoteRect(int index, in PartyLayout at) =>
        new(RowRect(index, in at).Right - (ButtonWidth * 2f) - ButtonGap - 6f, ButtonTop(index, in at), ButtonWidth, ButtonHeight);

    /// <summary>Gets the leader's remove button on row <paramref name="index"/>.</summary>
    public static RectangleF KickRect(int index, in PartyLayout at) => new(RowRect(index, in at).Right - ButtonWidth - 6f, ButtonTop(index, in at), ButtonWidth, ButtonHeight);

    /// <summary>Gets member <paramref name="index"/>'s health bar; it sits under the name's line.</summary>
    public static RectangleF HealthBar(int index, in PartyLayout at)
    {
        RectangleF row = RowRect(index, in at);
        return new RectangleF(X + Pad, row.Y + (at.IsCompact ? 18f : 16f), Width - (Pad * 2f), 6f);
    }

    /// <summary>Gets member <paramref name="index"/>'s mana bar; a compact row has none.</summary>
    public static RectangleF ManaBar(int index, in PartyLayout at)
    {
        RectangleF health = HealthBar(index, in at);
        return new RectangleF(health.X, health.Bottom + (at.IsCompact ? 0f : 1f), health.Width, at.IsCompact ? 0f : 4f);
    }

    /// <summary>Gets the top of member <paramref name="index"/>'s realm line, which no bar crosses.</summary>
    public static float RealmTop(int index, in PartyLayout at) => ManaBar(index, in at).Bottom + (at.IsCompact ? 0f : RealmGap);

    private static float ButtonTop(int index, in PartyLayout at) => at.IsCompact ? RowRect(index, in at).Y + 1f : RealmTop(index, in at) - 1f;

    /// <summary>
    /// Gets where a row's status word goes: at the right of the name's line, before the leader's buttons when a compact row
    /// has them there.
    /// </summary>
    public static RectangleF StatusRect(int index, in PartyLayout at, bool buttons, float width)
    {
        RectangleF row = RowRect(index, in at);
        float right = buttons && at.IsCompact ? PromoteRect(index, in at).X - 4f : row.Right - Pad;
        float y = row.Y + 1f;
        float shown = MathF.Min(width, MaxStatusWidth);
        return new RectangleF(right - shown, y, shown, ButtonHeight);
    }

    /// <summary>Gets where a row's name ends, clear of the buttons and of a status on the same line.</summary>
    public static float NameRight(int index, in PartyLayout at, bool buttons, float statusWidth)
    {
        if (statusWidth > 0f)
        {
            return StatusRect(index, in at, buttons, statusWidth).X - 4f;
        }

        return buttons && at.IsCompact ? PromoteRect(index, in at).X - 4f : RowRect(index, in at).Right - Pad;
    }

    /// <summary>
    /// Gets whether a row shows its status. A compact row with buttons has room for one short word only: that a member is
    /// dead or offline.
    /// </summary>
    public static bool ShowsStatus(PartyMemberView member, bool buttons, in PartyLayout at)
    {
        ArgumentNullException.ThrowIfNull(member);
        return !(buttons && at.IsCompact) || member.IsDead || !member.Online;
    }

    /// <summary>Draws the frame, its bars and buttons.</summary>
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, PartyView party, in PartyLayout at, Vector2? mouse)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(party);
        RectangleF frame = Rect(party, in at);
        HudPlate.Draw(spriteBatch, skin, in frame);
        RectangleF leave = LeaveRect(in at);
        UiButton.Draw(spriteBatch, skin, in leave, UiButtonKind.Danger, UiButton.Resolve(in leave, mouse, pointerDown: false));
        for (int i = 0; i < party.Members.Count; i++)
        {
            PartyMemberView member = party.Members[i];
            RectangleF row = RowRect(i, in at);
            // Every other row is shaded, so a realm line never reads as the next row's.
            if (i % 2 == 0)
            {
                skin.DrawFill(spriteBatch, new RectangleF(row.X + HudPlate.EdgeWidth, row.Y - 1f, row.Width - (HudPlate.EdgeWidth * 2f), row.Height + 2f), s_shade);
            }

            float alpha = IsAway(member) ? AwayBarAlpha : 1f;
            DrawBar(spriteBatch, skin, HealthBar(i, in at), member.Health, member.MaxHealth, UiPalette.HpFill, alpha);
            if (!at.IsCompact)
            {
                DrawBar(spriteBatch, skin, ManaBar(i, in at), member.Mana, member.MaxMana, UiPalette.MpFill, alpha);
            }

            if (party.IsLeader && i != party.SelfIndex)
            {
                RectangleF promote = PromoteRect(i, in at);
                RectangleF kick = KickRect(i, in at);
                UiButton.Draw(spriteBatch, skin, in promote, UiButtonKind.Secondary, UiButton.Resolve(in promote, mouse, pointerDown: false));
                UiButton.Draw(spriteBatch, skin, in kick, UiButtonKind.Danger, UiButton.Resolve(in kick, mouse, pointerDown: false));
            }
        }
    }

    /// <summary>Draws the title, names, realms, distances and button labels.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, PartyView party, in PartyLayout at, ProgressionConfig? progression)
    {
        ArgumentNullException.ThrowIfNull(party);
        this.Refresh(party, progression);
        ColorRgba outline = UiPalette.TextOutline;
        spriteBatch.DrawOutlinedString(font, GameText.Get("party.title"), new Vector2(X + Pad, at.Top + 4f), UiPalette.TextWarm, outline, UiMetrics.BodyScale);
        RectangleF leave = LeaveRect(in at);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("party.leave"), in leave, UiButtonState.Normal, UiMetrics.CaptionScale);
        for (int i = 0; i < party.Members.Count; i++)
        {
            PartyMemberView member = party.Members[i];
            RectangleF row = RowRect(i, in at);
            bool buttons = party.IsLeader && i != party.SelfIndex;
            string status = ShowsStatus(member, buttons, in at) ? this._status[i] : string.Empty;
            float statusWidth = status.Length == 0 ? 0f : MathF.Ceiling(font.MeasureString(status, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width);
            float nameRight = NameRight(i, in at, buttons, statusWidth);
            UiText.DrawTruncatedOutlinedString(spriteBatch, font, this._names[i], new Vector2(X + Pad, row.Y + 1f), nameRight - X - Pad, i == party.LeaderIndex ? s_gold : UiPalette.TextPrimary, outline, UiMetrics.CaptionScale);
            if (status.Length > 0)
            {
                RectangleF word = StatusRect(i, in at, buttons, statusWidth);
                UiText.DrawTruncatedOutlinedString(spriteBatch, font, status, new Vector2(word.X, word.Y), word.Width, member.IsDead ? s_dead : UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
            }

            if (!at.IsCompact)
            {
                float realmRight = buttons ? PromoteRect(i, in at).X - 4f : row.Right - Pad;
                UiText.DrawTruncatedOutlinedString(spriteBatch, font, this._realms[i], new Vector2(X + Pad, RealmTop(i, in at)), realmRight - X - Pad, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
            }

            if (buttons)
            {
                RectangleF promote = PromoteRect(i, in at);
                RectangleF kick = KickRect(i, in at);
                UiButton.DrawLabel(spriteBatch, font, GameText.Get("party.promote"), in promote, UiButtonState.Normal, 0.65f);
                UiButton.DrawLabel(spriteBatch, font, GameText.Get("party.kick"), in kick, UiButtonState.Normal, 0.65f);
            }
        }
    }

    /// <summary>Gets whether <paramref name="member"/> is out of the fight: down or without a connection.</summary>
    internal static bool IsAway(PartyMemberView member)
    {
        ArgumentNullException.ThrowIfNull(member);
        return !member.Online || member.IsDead;
    }

    private static void DrawBar(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF bar, int value, int max, ColorRgba fill, float alpha)
    {
        skin.DrawFill(spriteBatch, in bar, HudCardColors.Track.WithAlphaFactor(alpha));
        float ratio = Math.Clamp(value / MathF.Max(1f, max), 0f, 1f);
        skin.DrawFill(spriteBatch, bar with { Width = MathF.Round(bar.Width * ratio) }, fill.WithAlphaFactor(alpha));
    }

    private static string Status(PartyView party, int index)
    {
        PartyMemberView member = party.Members[index];
        if (!member.Online)
        {
            return GameText.Get("party.offline");
        }

        if (member.IsDead)
        {
            return GameText.Get("party.dead");
        }

        if (index == party.SelfIndex || member.WorldId.Length == 0 || party.Self.WorldId.Length == 0)
        {
            return string.Empty;
        }

        if (!string.Equals(member.WorldId, party.Self.WorldId, StringComparison.Ordinal))
        {
            return WorldNames.Get(member.WorldId);
        }

        float tiles = Vector2.Distance(new Vector2(member.X, member.Y), new Vector2(party.Self.X, party.Self.Y)) / TileSize;
        return GameText.Format("party.distance", new TextArg("tiles", (int)tiles));
    }

    private void Refresh(PartyView party, ProgressionConfig? progression)
    {
        int version = GameText.Current.Version;
        if (ReferenceEquals(this._textFor, party) && this._textVersion == version)
        {
            return;
        }

        this._textFor = party;
        this._textVersion = version;
        for (int i = 0; i < party.Members.Count; i++)
        {
            PartyMemberView member = party.Members[i];
            this._names[i] = i == party.LeaderIndex ? GameText.Format("party.leader_name", new TextArg("name", member.Name)) : member.Name;
            this._status[i] = Status(party, i);
            this._realms[i] = member.Power == 0UL ? string.Empty : GameText.PowerRealmName(progression?.PowerRealms.Resolve(member.Power)?.Code ?? "forsaken_stray");
        }
    }
}
