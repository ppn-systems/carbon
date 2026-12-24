// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Party;

/// <summary>
/// The party frame on the left, under the player target frame (ADR-101 D7): each member's name, realm, health, mana and
/// where it is, a leave button, and for the leader the promote and remove buttons of each other member. A dead or
/// disconnected member is told by words, not only by colour.
/// </summary>
internal sealed class PartyFrameWidget
{
    private const float X = 16f;
    private const float Y = 182f;
    private const float Width = 232f;
    private const float HeaderHeight = 24f;
    private const float RowHeight = 40f;
    private const float ButtonWidth = 52f;
    private const float ButtonHeight = 16f;
    private const float ButtonGap = 3f;
    private const float TileSize = 32f;

    private static readonly ColorRgba s_gold = new(250, 204, 21, 255);
    private static readonly ColorRgba s_dead = new(248, 113, 113, 255);

    // Texts are built once per server message and language, so the frame path does not allocate in steady state.
    private readonly string[] _names = new string[Carbon.Contracts.Social.SocialLimits.MaxPartyMembers];
    private readonly string[] _status = new string[Carbon.Contracts.Social.SocialLimits.MaxPartyMembers];
    private readonly string[] _realms = new string[Carbon.Contracts.Social.SocialLimits.MaxPartyMembers];
    private PartyView? _textFor;
    private int _textVersion;

    /// <summary>Gets the whole frame.</summary>
    public static RectangleF Rect(PartyView party) => new(X, Y, Width, HeaderHeight + (party.Members.Count * RowHeight) + 4f);

    /// <summary>Gets the leave button.</summary>
    public static RectangleF LeaveRect() => new(X + Width - 66f, Y + 3f, 60f, HeaderHeight - 6f);

    /// <summary>Gets the row of member <paramref name="index"/>.</summary>
    public static RectangleF RowRect(int index) => new(X + 4f, Y + HeaderHeight + (index * RowHeight), Width - 8f, RowHeight - 2f);

    /// <summary>Gets the leader's promote button on row <paramref name="index"/>.</summary>
    public static RectangleF PromoteRect(int index) =>
        new(RowRect(index).Right - (ButtonWidth * 2f) - ButtonGap - 2f, RowRect(index).Y + 2f, ButtonWidth, ButtonHeight);

    /// <summary>Gets the leader's remove button on row <paramref name="index"/>.</summary>
    public static RectangleF KickRect(int index) => new(RowRect(index).Right - ButtonWidth - 2f, RowRect(index).Y + 2f, ButtonWidth, ButtonHeight);

    /// <summary>Draws the frames.</summary>
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, PartyView party, Vector2? mouse)
    {
        ArgumentNullException.ThrowIfNull(party);
        skin.DrawPanel(spriteBatch, UiPanelStyle.OrnateHighlight, Rect(party), UiPalette.WindowFill, UiPalette.BorderOuter);
        RectangleF leave = LeaveRect();
        UiButton.Draw(spriteBatch, skin, in leave, UiButtonKind.Danger, UiButton.Resolve(in leave, mouse, pointerDown: false));
        for (int i = 0; i < party.Members.Count; i++)
        {
            RectangleF row = RowRect(i);
            skin.DrawInset(spriteBatch, in row, UiPalette.SlotFill, UiPalette.BorderSubtle);
            if (party.IsLeader && i != party.SelfIndex)
            {
                RectangleF promote = PromoteRect(i);
                RectangleF kick = KickRect(i);
                UiButton.Draw(spriteBatch, skin, in promote, UiButtonKind.Secondary, UiButton.Resolve(in promote, mouse, pointerDown: false));
                UiButton.Draw(spriteBatch, skin, in kick, UiButtonKind.Danger, UiButton.Resolve(in kick, mouse, pointerDown: false));
            }
        }
    }

    /// <summary>Draws the health and mana bars.</summary>
    public static void DrawGeometry(GeometryBatch batch, PartyView party)
    {
        ArgumentNullException.ThrowIfNull(party);
        for (int i = 0; i < party.Members.Count; i++)
        {
            PartyMemberView member = party.Members[i];
            RectangleF row = RowRect(i);
            DrawBar(batch, new RectangleF(row.X + 6f, row.Y + 20f, row.Width - 12f, 6f), member.Health, member.MaxHealth, UiPalette.HpFill);
            DrawBar(batch, new RectangleF(row.X + 6f, row.Y + 29f, row.Width - 12f, 3f), member.Mana, member.MaxMana, UiPalette.PrimaryFill);
        }
    }

    /// <summary>Draws the title, names, realms, distances and button labels.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, PartyView party, ProgressionConfig? progression)
    {
        ArgumentNullException.ThrowIfNull(party);
        this.Refresh(party, progression);
        ColorRgba outline = UiPalette.TextOutline;
        spriteBatch.DrawOutlinedString(font, GameText.Get("party.title"), new Vector2(X + 10f, Y + 4f), UiPalette.TextWarm, outline, 1, 0.85f);
        RectangleF leave = LeaveRect();
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("party.leave"), in leave, UiButtonState.Normal, 0.75f);
        for (int i = 0; i < party.Members.Count; i++)
        {
            PartyMemberView member = party.Members[i];
            RectangleF row = RowRect(i);
            bool buttons = party.IsLeader && i != party.SelfIndex;
            float nameWidth = buttons ? PromoteRect(i).X - row.X - 9f : row.Width - 62f;
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, this._names[i], new Vector2(row.X + 6f, row.Y + 2f), nameWidth, i == party.LeaderIndex ? s_gold : UiPalette.TextPrimary, outline, 0.8f);
            string status = this._status[i];
            if (status.Length > 0)
            {
                ColorRgba color = member.IsDead ? s_dead : UiPalette.TextMuted;
                // The leader's buttons take the top line, so the status moves to the realm's.
                float statusY = buttons ? row.Y + 30f : row.Y + 3f;
                NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, status, new Vector2(row.Right - 58f, statusY), 56f, color, outline, buttons ? 0.55f : 0.68f);
            }

            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, this._realms[i], new Vector2(row.X + 6f, row.Y + 31f), row.Width - (buttons ? 70f : 12f), UiPalette.TextMuted, outline, 0.55f);
            if (buttons)
            {
                RectangleF promote = PromoteRect(i);
                RectangleF kick = KickRect(i);
                UiButton.DrawLabel(spriteBatch, font, GameText.Get("party.promote"), in promote, UiButtonState.Normal, 0.65f);
                UiButton.DrawLabel(spriteBatch, font, GameText.Get("party.kick"), in kick, UiButtonState.Normal, 0.65f);
            }
        }
    }

    private static void DrawBar(GeometryBatch batch, RectangleF bar, int value, int max, ColorRgba fill)
    {
        batch.FillRectangle(new RectangleF(bar.X - 1f, bar.Y - 1f, bar.Width + 2f, bar.Height + 2f), UiPalette.BarRim);
        batch.FillRectangle(bar, UiPalette.SlotFill);
        float ratio = Math.Clamp(value / MathF.Max(1f, max), 0f, 1f);
        batch.FillRectangle(new RectangleF(bar.X, bar.Y, bar.Width * ratio, bar.Height), fill);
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
            return GameText.Get(member.WorldId switch
            {
                "skyhaven" => "party.world.skyhaven",
                "overworld" => "party.world.overworld",
                "caverns" => "party.world.caverns",
                "tower" => "party.world.tower",
                "warfield" => "party.world.warfield",
                "rift" => "party.world.rift",
                _ => "party.world.elsewhere",
            });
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
