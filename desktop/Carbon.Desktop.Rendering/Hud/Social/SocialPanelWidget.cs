// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Rendering.Hud.Chat;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Hud.Social;

/// <summary>
/// The Social panel (ADR-060): clean dark-fantasy card with Friends &amp; Guild tabs, live presence halos,
/// a vector guild crest banner, rank badges, scrollbar, quick Add Friend action, and contextual row menus.
/// </summary>
internal sealed class SocialPanelWidget
{
    private const float TextScale = 0.88f;
    private const float TabScale = 0.88f;
    private const float SmallScale = UiMetrics.CaptionScale;
    private const float DotRadius = 3.5f;

    private string? _emptyKey;
    private int _emptyVersion = -1;
    private string[] _emptyLines = [];

    private static readonly ColorRgba s_online = new(74, 222, 128, 255);
    private static readonly ColorRgba s_onlineHalo = new(74, 222, 128, 60);
    private static readonly ColorRgba s_offline = new(100, 110, 125, 255);
    private static readonly ColorRgba s_leader = new(250, 204, 21, 255);
    private static readonly ColorRgba s_officer = new(186, 206, 232, 255);
    private static readonly ColorRgba s_hover = new(218, 174, 86, 30);
    private static readonly ColorRgba s_altRow = new(255, 255, 255, 8);
    private static readonly ColorRgba s_tabActive = new(32, 42, 60, 225);
    private static readonly ColorRgba s_tabHover = new(255, 255, 255, 18);
    private static readonly ColorRgba s_guildBannerFill = new(18, 34, 30, 228);
    private static readonly ColorRgba s_guildBannerBorder = new(116, 202, 144, 155);
    private static readonly ColorRgba s_crestFill = new(44, 96, 70, 255);
    private static readonly ColorRgba s_crestTrim = new(218, 174, 86, 255);
    private static readonly ColorRgba s_scrollTrack = new(255, 255, 255, 22);
    private static readonly ColorRgba s_scrollThumb = new(218, 174, 86, 190);
    private static readonly ColorRgba s_menuHover = new(218, 174, 86, 46);
    private static readonly ColorRgba s_dangerText = new(252, 165, 165, 255);

    private readonly SocialPanelState _state;
    private SocialSnapshot _snapshot = SocialSnapshot.Empty;
    private string _self = string.Empty;
    private Vector2? _hoverMouse;
    private int _hoverMenuItem = -1;
    private readonly CachedText _friendsTab = new();
    private readonly CachedText _guildOnlineSummary = new();
    private readonly CachedLabel<(string Tag, string Name)> _guildTitle = new();
    private readonly CachedLabel<int> _friendCount = new();

    /// <summary>Initializes a new instance of the <see cref="SocialPanelWidget"/> class.</summary>
    /// <param name="state">The panel state.</param>
    public SocialPanelWidget(SocialPanelState state) => _state = state ?? throw new ArgumentNullException(nameof(state));

    /// <summary>Takes the latest snapshot and tracks hovered row and menu item.</summary>
    internal void Update(ISocialSession social, string selfName, float dt, Vector2? mouse, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(social);
        _snapshot = social.Snapshot;
        _self = selfName ?? string.Empty;
        _state.Step(dt);
        _state.HoverRow = -1;
        _hoverMouse = mouse;
        _hoverMenuItem = -1;
        if (!_state.IsOpen || mouse is not Vector2 m)
        {
            return;
        }

        if (_state.IsMenuOpen)
        {
            RectangleF menu = SocialPanelLayout.GetMenuRect(_state.MenuAnchor, _state.MenuItems.Count, viewportWidth, viewportHeight);
            if (menu.Contains(m))
            {
                _hoverMenuItem = Math.Clamp((int)((m.Y - menu.Y - 2f) / SocialPanelLayout.MenuItemHeight), 0, _state.MenuItems.Count - 1);
            }

            return;
        }

        RectangleF list = SocialPanelLayout.GetListRect(SocialPanelLayout.GetPanelRect(viewportWidth, viewportHeight), this.HasHeader);
        if (list.Contains(m) && m.Y >= list.Y + 4f)
        {
            int index = _state.ScrollRows + (int)((m.Y - list.Y - 4f) / SocialPanelLayout.RowHeight);
            _state.HoverRow = index < this.RowCount ? index : -1;
        }
    }

    /// <summary>Handles a left click; returns whether the panel used it.</summary>
    internal bool HandleClick(ISocialSession social, ChatPanelState chat, Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(social);
        ArgumentNullException.ThrowIfNull(chat);
        if (!_state.IsOpen)
        {
            return false;
        }

        if (_state.IsMenuOpen)
        {
            RectangleF menu = SocialPanelLayout.GetMenuRect(_state.MenuAnchor, _state.MenuItems.Count, viewportWidth, viewportHeight);
            string name = _state.MenuName;
            if (menu.Contains(mouse))
            {
                int item = Math.Clamp((int)((mouse.Y - menu.Y - 2f) / SocialPanelLayout.MenuItemHeight), 0, _state.MenuItems.Count - 1);
                SocialMenuAction action = _state.MenuItems[item];
                _state.CloseMenu();
                Run(social, chat, action, name);
                return true;
            }

            _state.CloseMenu();
        }

        RectangleF panel = SocialPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        if (!panel.Contains(mouse))
        {
            return false;
        }

        if (SocialPanelLayout.GetCloseRect(in panel).Contains(mouse))
        {
            _state.Close();
            return true;
        }

        for (int t = 0; t < 2; t++)
        {
            if (SocialPanelLayout.GetTabRect(in panel, (SocialTab)t).Contains(mouse))
            {
                _state.SelectTab((SocialTab)t);
                return true;
            }
        }

        if (this.TryHandleFooter(social, chat, in panel, mouse))
        {
            return true;
        }

        RectangleF list = SocialPanelLayout.GetListRect(in panel, this.HasHeader);
        if (list.Contains(mouse) && mouse.Y >= list.Y + 4f)
        {
            int index = _state.ScrollRows + (int)((mouse.Y - list.Y - 4f) / SocialPanelLayout.RowHeight);
            this.OpenRowMenu(index, mouse);
        }

        return true;
    }

    /// <summary>Scrolls the list when the wheel turns over the panel.</summary>
    internal bool HandleScroll(int slotDelta, Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        RectangleF panel = SocialPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        if (!_state.IsOpen || slotDelta == 0 || !panel.Contains(mouse))
        {
            return false;
        }

        int visible = SocialPanelLayout.VisibleRows(SocialPanelLayout.GetListRect(in panel, this.HasHeader));
        _state.ScrollRows = Math.Clamp(_state.ScrollRows + Math.Sign(slotDelta), 0, Math.Max(0, this.RowCount - visible));
        return true;
    }

    /// <summary>Gets the menu entries for a friend (ADR-060).</summary>
    internal static int FriendMenu(in FriendEntry friend, SocialSnapshot snapshot, Span<SocialMenuAction> output)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        int n = 0;
        if (friend.Online)
        {
            output[n++] = SocialMenuAction.Whisper;
            if (snapshot.MyRank >= GuildRank.Officer && !IsMember(snapshot, friend.Name))
            {
                output[n++] = SocialMenuAction.InviteToGuild;
            }
        }

        output[n++] = SocialMenuAction.RemoveFriend;
        return n;
    }

    /// <summary>Gets the menu entries for a guild member, following the rank rules (ADR-060 D4).</summary>
    internal static int MemberMenu(in GuildMemberEntry member, SocialSnapshot snapshot, string selfName, Span<SocialMenuAction> output)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (string.Equals(member.Name, selfName, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        int n = 0;
        GuildRank me = snapshot.MyRank;
        if (member.Online)
        {
            output[n++] = SocialMenuAction.Whisper;
        }

        if (me == GuildRank.Leader && member.Rank == GuildRank.Member)
        {
            output[n++] = SocialMenuAction.Promote;
        }

        if (me == GuildRank.Leader && member.Rank == GuildRank.Officer)
        {
            output[n++] = SocialMenuAction.Demote;
        }

        if (me == GuildRank.Leader)
        {
            output[n++] = SocialMenuAction.MakeLeader;
        }

        if (me >= GuildRank.Officer && me > member.Rank)
        {
            output[n++] = SocialMenuAction.Kick;
        }

        return n;
    }

    /// <summary>Draws the card, tabs, banner, list surface, footer buttons, and context menu.</summary>
    internal void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, int viewportWidth, int viewportHeight)
    {
        if (!_state.IsOpen)
        {
            return;
        }

        RectangleF panel = SocialPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        skin.DrawWindow(spriteBatch, in panel, UiPalette.BorderOuter, 242);

        RectangleF closeRect = SocialPanelLayout.GetCloseRect(in panel);
        bool closeHover = _hoverMouse is Vector2 cm && closeRect.Contains(cm);
        skin.DrawButton(
            spriteBatch,
            in closeRect,
            closeHover ? UiPalette.DangerFill : UiPalette.SlotFill,
            closeHover ? UiPalette.DangerBorder : UiPalette.BorderSubtle);

        if (this.HasHeader)
        {
            skin.DrawInset(spriteBatch, SocialPanelLayout.GetHeaderRect(in panel), s_guildBannerFill, s_guildBannerBorder);
        }

        skin.DrawInset(spriteBatch, SocialPanelLayout.GetListRect(in panel, this.HasHeader), UiPalette.SlotFill, UiPalette.BorderSubtle);

        if (_state.ActiveTab == SocialTab.Friends)
        {
            RectangleF addBtn = SocialPanelLayout.GetFriendsAddButtonRect(in panel);
            bool addHover = _hoverMouse is Vector2 am && addBtn.Contains(am);
            skin.DrawButton(
                spriteBatch,
                in addBtn,
                addHover ? UiPalette.SlotHoverFill : UiPalette.SlotFill,
                addHover ? UiPalette.BorderActive : UiPalette.BorderSubtle);
        }
        else
        {
            int buttons = this.FooterButtons;
            for (int i = 0; i < buttons; i++)
            {
                RectangleF btnRect = SocialPanelLayout.GetFooterButtonRect(in panel, i, buttons);
                bool hover = _hoverMouse is Vector2 bm && btnRect.Contains(bm);
                (ColorRgba fill, ColorRgba border) = this.FooterColors(i, hover);
                skin.DrawButton(spriteBatch, in btnRect, fill, border);
            }
        }

        if (_state.IsMenuOpen)
        {
            skin.DrawCard(spriteBatch, SocialPanelLayout.GetMenuRect(_state.MenuAnchor, _state.MenuItems.Count, viewportWidth, viewportHeight), UiPalette.BorderOuter);
        }
    }

    /// <summary>Draws active tab accents, crest shield, presence halos, rank icons, scrollbar, and context menu hover.</summary>
    internal void DrawGeometry(GeometryBatch batch, IVectorArtStore? art, int viewportWidth, int viewportHeight)
    {
        if (!_state.IsOpen)
        {
            return;
        }

        RectangleF panel = SocialPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        for (int t = 0; t < 2; t++)
        {
            SocialTab tab = (SocialTab)t;
            RectangleF tabRect = SocialPanelLayout.GetTabRect(in panel, tab);
            bool active = tab == _state.ActiveTab;
            bool hovered = !active && _hoverMouse is Vector2 tm && tabRect.Contains(tm);
            if (active)
            {
                batch.FillRectangle(in tabRect, s_tabActive);
                batch.FillRectangle(new RectangleF(tabRect.X + 2f, tabRect.Bottom - 2f, MathF.Max(0f, tabRect.Width - 4f), 2f), UiPalette.BorderActive);
            }
            else if (hovered)
            {
                batch.FillRectangle(in tabRect, s_tabHover);
            }
        }

        RectangleF close = SocialPanelLayout.GetCloseRect(in panel);
        UiGlyphs.DrawClose(batch, in close, UiPalette.TextPrimary);

        if (this.HasHeader)
        {
            RectangleF header = SocialPanelLayout.GetHeaderRect(in panel);
            DrawGuildCrest(batch, new Vector2(header.X + 20f, header.Y + (header.Height * 0.5f)));
        }

        RectangleF list = SocialPanelLayout.GetListRect(in panel, this.HasHeader);
        int visible = SocialPanelLayout.VisibleRows(in list);
        for (int j = 0; j < visible; j++)
        {
            int index = _state.ScrollRows + j;
            if (index >= this.RowCount)
            {
                break;
            }

            RectangleF row = SocialPanelLayout.GetRowRect(in list, j);
            if (index == _state.HoverRow)
            {
                batch.FillRectangle(in row, s_hover);
                batch.FillRectangle(new RectangleF(row.X, row.Y + 2f, 2f, MathF.Max(0f, row.Height - 4f)), UiPalette.BorderActive);
            }
            else if ((index & 1) == 1)
            {
                batch.FillRectangle(in row, s_altRow);
            }

            float cy = row.Y + (row.Height * 0.5f);
            bool online = _state.ActiveTab == SocialTab.Friends ? _snapshot.Friends[index].Online : _snapshot.Members[index].Online;
            Vector2 dotCenter = new(row.X + 12f, cy);
            if (online)
            {
                batch.FillCircle(dotCenter, DotRadius + 2.5f, s_onlineHalo, 12);
                batch.FillCircle(dotCenter, DotRadius, s_online, 12);
            }
            else
            {
                batch.DrawCircle(dotCenter, DotRadius - 0.5f, s_offline, 12, 1.4f);
            }

            if (_state.ActiveTab == SocialTab.Guild)
            {
                DrawRankMark(batch, _snapshot.Members[index].Rank, new Vector2(row.X + 27f, cy));
            }
        }

        if (this.RowCount > visible && visible > 0)
        {
            RectangleF track = SocialPanelLayout.GetScrollbarTrackRect(in list);
            batch.FillRectangle(in track, s_scrollTrack);
            float thumbH = MathF.Max(16f, track.Height * ((float)visible / this.RowCount));
            int maxScroll = Math.Max(1, this.RowCount - visible);
            float ratio = (float)_state.ScrollRows / maxScroll;
            batch.FillRectangle(new RectangleF(track.X, track.Y + ((track.Height - thumbH) * ratio), track.Width, thumbH), s_scrollThumb);
        }

        if (_state.IsMenuOpen && _hoverMenuItem >= 0 && _hoverMenuItem < _state.MenuItems.Count)
        {
            RectangleF menu = SocialPanelLayout.GetMenuRect(_state.MenuAnchor, _state.MenuItems.Count, viewportWidth, viewportHeight);
            RectangleF item = new(menu.X + 3f, menu.Y + 2f + (_hoverMenuItem * SocialPanelLayout.MenuItemHeight), menu.Width - 6f, SocialPanelLayout.MenuItemHeight);
            batch.FillRectangle(in item, s_menuHover);
        }

        if (_state.ActiveTab == SocialTab.Guild && !_snapshot.InGuild && art is not null && art.TryGetUiIcon("coin", out CompiledItemVectorArt? coin))
        {
            RectangleF button = SocialPanelLayout.GetFooterButtonRect(in panel, 0, 1);
            VectorRigRenderer.DrawItemIcon(batch, coin, new Vector2(button.X + 20f, button.Y + (button.Height * 0.5f)), 14f);
        }
    }

    /// <summary>Draws the tab labels, guild banner, rows with rank labels, footer controls, and context menu.</summary>
    internal void DrawText(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth, int viewportHeight)
    {
        if (!_state.IsOpen)
        {
            return;
        }

        RectangleF panel = SocialPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        ColorRgba outline = UiPalette.TextOutline;
        string friendsLabel = _friendsTab.Format("social.tab.friends", new TextArg("online", _snapshot.FriendsOnline), new TextArg("count", _snapshot.Friends.Count));
        DrawTabLabel(spriteBatch, font, friendsLabel, SocialPanelLayout.GetTabRect(in panel, SocialTab.Friends), _state.ActiveTab == SocialTab.Friends);
        DrawTabLabel(spriteBatch, font, GameText.Get("social.tab.guild"), SocialPanelLayout.GetTabRect(in panel, SocialTab.Guild), _state.ActiveTab == SocialTab.Guild);

        if (this.HasHeader)
        {
            RectangleF header = SocialPanelLayout.GetHeaderRect(in panel);
            int onlineMembers = CountOnlineMembers(_snapshot.Members);
            string title = NineSliceUiSkin.TruncateToWidth(font, _guildTitle.Get((_snapshot.GuildTag, _snapshot.GuildName), static k => $"[{k.Tag}] {k.Name}"), header.Width - 46f, 0.94f);
            spriteBatch.DrawOutlinedString(font, title, new Vector2(header.X + 38f, header.Y + 6f), ChatLineFormatter.GuildColor, outline, 1, 0.94f);

            string summary = NineSliceUiSkin.TruncateToWidth(
                font,
                _guildOnlineSummary.Format(
                    "social.guild.members_online",
                    new TextArg("online", onlineMembers),
                    new TextArg("count", _snapshot.Members.Count),
                    new TextArg("max", SocialLimits.MaxGuildMembers)),
                header.Width - 46f,
                SmallScale);
            spriteBatch.DrawOutlinedString(font, summary, new Vector2(header.X + 38f, header.Y + 25f), UiPalette.TextMuted, outline, 1, SmallScale);
        }

        RectangleF list = SocialPanelLayout.GetListRect(in panel, this.HasHeader);
        int visible = SocialPanelLayout.VisibleRows(in list);
        float nameX = _state.ActiveTab == SocialTab.Guild ? 40f : 24f;
        float textH = font.LineHeight * TextScale;
        float rankH = font.LineHeight * SmallScale;
        for (int j = 0; j < visible; j++)
        {
            int index = _state.ScrollRows + j;
            if (index >= this.RowCount)
            {
                break;
            }

            RectangleF row = SocialPanelLayout.GetRowRect(in list, j);
            (string name, bool online) = _state.ActiveTab == SocialTab.Friends
                ? (_snapshot.Friends[index].Name, _snapshot.Friends[index].Online)
                : (_snapshot.Members[index].Name, _snapshot.Members[index].Online);

            float rightReserved = 6f;
            if (_state.ActiveTab == SocialTab.Guild)
            {
                GuildRank rank = _snapshot.Members[index].Rank;
                string rankText = GameText.Get(RankKey(rank));
                float rankW = font.MeasureString(rankText, TextLayoutOptions.Default, SmallScale).Width;
                ColorRgba rankColor = rank switch
                {
                    GuildRank.Leader => s_leader,
                    GuildRank.Officer => s_officer,
                    GuildRank.None or GuildRank.Member or _ => UiPalette.TextMuted,
                };
                float rankY = row.Y + MathF.Floor((row.Height - rankH) * 0.5f);
                spriteBatch.DrawOutlinedString(font, rankText, new Vector2(row.Right - rankW - 6f, rankY), rankColor, outline, 1, SmallScale);
                rightReserved = rankW + 14f;
            }

            ColorRgba color = online ? UiPalette.TextPrimary : UiPalette.TextMuted;
            string label = NineSliceUiSkin.TruncateToWidth(font, name, MathF.Max(20f, row.Width - nameX - rightReserved), TextScale);
            float nameY = row.Y + MathF.Floor((row.Height - textH) * 0.5f);
            spriteBatch.DrawOutlinedString(font, label, new Vector2(row.X + nameX, nameY), color, outline, 1, TextScale);
        }

        if (this.RowCount == 0)
        {
            this.DrawEmptyState(spriteBatch, font, in list, outline);
        }

        if (_state.ActiveTab == SocialTab.Friends)
        {
            RectangleF addBtn = SocialPanelLayout.GetFriendsAddButtonRect(in panel);
            string addLabel = NineSliceUiSkin.TruncateToWidth(font, GameText.Get("social.menu.add_friend"), addBtn.Width - 12f, TextScale);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, addLabel, in addBtn, UiPalette.TextPrimary, outline, TextScale);

            string count = _friendCount.Get(_snapshot.Friends.Count, static n => string.Create(CultureInfo.InvariantCulture, $"{n}/{SocialLimits.MaxFriends}"));
            float countW = font.MeasureString(count, TextLayoutOptions.Default, SmallScale).Width;
            float countY = addBtn.Y + MathF.Floor((addBtn.Height - (font.LineHeight * SmallScale)) * 0.5f);
            spriteBatch.DrawOutlinedString(font, count, new Vector2(panel.Right - SocialPanelLayout.Pad - countW - 2f, countY), UiPalette.TextMuted, outline, 1, SmallScale);
        }
        else
        {
            int buttons = this.FooterButtons;
            for (int i = 0; i < buttons; i++)
            {
                RectangleF button = SocialPanelLayout.GetFooterButtonRect(in panel, i, buttons);
                RectangleF textRect = !_snapshot.InGuild ? new(button.X + 26f, button.Y, MathF.Max(0f, button.Width - 32f), button.Height) : button;
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, NineSliceUiSkin.TruncateToWidth(font, this.FooterLabel(i), textRect.Width - 6f, TextScale), in textRect, UiPalette.TextPrimary, outline, TextScale);
            }
        }

        if (_state.IsMenuOpen)
        {
            RectangleF menu = SocialPanelLayout.GetMenuRect(_state.MenuAnchor, _state.MenuItems.Count, viewportWidth, viewportHeight);
            for (int i = 0; i < _state.MenuItems.Count; i++)
            {
                RectangleF item = new(menu.X, menu.Y + 2f + (i * SocialPanelLayout.MenuItemHeight), menu.Width, SocialPanelLayout.MenuItemHeight);
                ColorRgba color = _state.MenuItems[i] is SocialMenuAction.Kick or SocialMenuAction.RemoveFriend ? s_dangerText : UiPalette.TextPrimary;
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get(MenuKey(_state.MenuItems[i])), in item, color, outline, SmallScale);
            }
        }
    }

    private bool HasHeader => _state.ActiveTab == SocialTab.Guild && _snapshot.InGuild;

    private int RowCount => _state.ActiveTab == SocialTab.Friends ? _snapshot.Friends.Count : _snapshot.Members.Count;

    /// <summary>Friends: quick-add + counter. Guild: Create, or Leave (+ Disband for the leader).</summary>
    private int FooterButtons => _state.ActiveTab == SocialTab.Friends ? 0
        : !_snapshot.InGuild ? 1
        : _snapshot.MyRank == GuildRank.Leader ? 2
        : 1;

    private static void Run(ISocialSession social, ChatPanelState chat, SocialMenuAction action, string name)
    {
        switch (action)
        {
            case SocialMenuAction.Whisper:
                chat.BeginWhisper(name);
                break;
            case SocialMenuAction.InviteToGuild:
                _ = social.TryGuild(GuildAction.Invite, name);
                break;
            case SocialMenuAction.RemoveFriend:
                _ = social.TryFriend(FriendAction.Remove, name);
                break;
            case SocialMenuAction.Promote:
                _ = social.TryGuild(GuildAction.Promote, name);
                break;
            case SocialMenuAction.Demote:
                _ = social.TryGuild(GuildAction.Demote, name);
                break;
            case SocialMenuAction.MakeLeader:
                _ = social.TryGuild(GuildAction.TransferLeader, name);
                break;
            case SocialMenuAction.Kick:
                _ = social.TryGuild(GuildAction.Kick, name);
                break;
            default:
                break;
        }
    }

    private static string MenuKey(SocialMenuAction action) => action switch
    {
        SocialMenuAction.Whisper => "chat.menu.whisper",
        SocialMenuAction.InviteToGuild => "social.menu.invite",
        SocialMenuAction.RemoveFriend => "social.menu.remove_friend",
        SocialMenuAction.Promote => "social.menu.promote",
        SocialMenuAction.Demote => "social.menu.demote",
        SocialMenuAction.MakeLeader => "social.menu.make_leader",
        SocialMenuAction.Kick => "social.menu.kick",
        _ => "chat.menu.whisper",
    };

    private static string RankKey(GuildRank rank) => rank switch
    {
        GuildRank.Leader => "social.rank.leader",
        GuildRank.Officer => "social.rank.officer",
        GuildRank.None or GuildRank.Member or _ => "social.rank.member",
    };

    private static int CountOnlineMembers(System.Collections.Generic.IReadOnlyList<GuildMemberEntry> members)
    {
        int count = 0;
        for (int i = 0; i < members.Count; i++)
        {
            if (members[i].Online)
            {
                count++;
            }
        }

        return count;
    }

    private static bool IsMember(SocialSnapshot snapshot, string name)
    {
        for (int i = 0; i < snapshot.Members.Count; i++)
        {
            if (string.Equals(snapshot.Members[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static void DrawTabLabel(SpriteBatch spriteBatch, BitmapFont font, string text, RectangleF rect, bool active)
    {
        string label = NineSliceUiSkin.TruncateToWidth(font, text, rect.Width - 6f, TabScale);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, label, in rect, active ? UiPalette.TextWarm : UiPalette.TextPrimary, UiPalette.TextOutline, TabScale);
    }

    private static void DrawGuildCrest(GeometryBatch batch, Vector2 c)
    {
        batch.FillRectangle(new RectangleF(c.X - 9f, c.Y - 10f, 18f, 12f), s_crestFill);
        batch.FillTriangle(new Vector2(c.X - 9f, c.Y + 2f), new Vector2(c.X + 9f, c.Y + 2f), new Vector2(c.X, c.Y + 12f), s_crestFill);
        batch.DrawLine(new Vector2(c.X - 9f, c.Y - 10f), new Vector2(c.X + 9f, c.Y - 10f), s_crestTrim, 1.5f);
        batch.DrawLine(new Vector2(c.X - 9f, c.Y - 10f), new Vector2(c.X - 9f, c.Y + 2f), s_crestTrim, 1.5f);
        batch.DrawLine(new Vector2(c.X + 9f, c.Y - 10f), new Vector2(c.X + 9f, c.Y + 2f), s_crestTrim, 1.5f);
        batch.DrawLine(new Vector2(c.X - 9f, c.Y + 2f), new Vector2(c.X, c.Y + 12f), s_crestTrim, 1.5f);
        batch.DrawLine(new Vector2(c.X + 9f, c.Y + 2f), new Vector2(c.X, c.Y + 12f), s_crestTrim, 1.5f);
        batch.FillRectangle(new RectangleF(c.X - 1f, c.Y - 6f, 2f, 10f), s_crestTrim);
        batch.FillRectangle(new RectangleF(c.X - 4f, c.Y - 3f, 8f, 2f), s_crestTrim);
    }

    /// <summary>A crown for the leader, a chevron for officers, nothing for members.</summary>
    private static void DrawRankMark(GeometryBatch batch, GuildRank rank, Vector2 c)
    {
        if (rank == GuildRank.Leader)
        {
            batch.FillRectangle(new RectangleF(c.X - 5f, c.Y + 1f, 10f, 3f), s_leader);
            batch.FillTriangle(new Vector2(c.X - 5f, c.Y + 1f), new Vector2(c.X - 5f, c.Y - 5f), new Vector2(c.X - 1.5f, c.Y + 1f), s_leader);
            batch.FillTriangle(new Vector2(c.X - 2.5f, c.Y + 1f), new Vector2(c.X, c.Y - 6f), new Vector2(c.X + 2.5f, c.Y + 1f), s_leader);
            batch.FillTriangle(new Vector2(c.X + 1.5f, c.Y + 1f), new Vector2(c.X + 5f, c.Y - 5f), new Vector2(c.X + 5f, c.Y + 1f), s_leader);
        }
        else if (rank == GuildRank.Officer)
        {
            batch.DrawLine(new Vector2(c.X - 4f, c.Y - 1f), new Vector2(c.X, c.Y - 5f), s_officer, 2f);
            batch.DrawLine(new Vector2(c.X, c.Y - 5f), new Vector2(c.X + 4f, c.Y - 1f), s_officer, 2f);
            batch.DrawLine(new Vector2(c.X - 4f, c.Y + 3f), new Vector2(c.X, c.Y - 1f), s_officer, 2f);
            batch.DrawLine(new Vector2(c.X, c.Y - 1f), new Vector2(c.X + 4f, c.Y + 3f), s_officer, 2f);
        }
    }

    /// <summary>Gets the Create button label: the cost grouped like every other gold amount (invariant, <c>10,000</c>).</summary>
    internal static string CreateLabel(long costGold) =>
        GameText.Format("social.guild.create", new TextArg("cost", costGold.ToString("N0", CultureInfo.InvariantCulture)));

    /// <summary>Gets the localization key of the line an empty list shows on <paramref name="tab"/>.</summary>
    internal static string EmptyStateKey(SocialTab tab) => tab == SocialTab.Friends ? "social.empty.friends" : "social.empty.guild";

    private void DrawEmptyState(SpriteBatch spriteBatch, BitmapFont font, in RectangleF list, ColorRgba outline)
    {
        string key = EmptyStateKey(_state.ActiveTab);
        int version = GameText.Current.Version;
        if (!string.Equals(key, _emptyKey, StringComparison.Ordinal) || version != _emptyVersion)
        {
            _emptyKey = key;
            _emptyVersion = version;
            _emptyLines = GameText.Get(key).Split('\n');
        }

        float y = list.Y + 22f;
        for (int i = 0; i < _emptyLines.Length; i++)
        {
            string line = NineSliceUiSkin.TruncateToWidth(font, _emptyLines[i], list.Width - 16f, SmallScale);
            float w = font.MeasureString(line, TextLayoutOptions.Default, SmallScale).Width;
            spriteBatch.DrawOutlinedString(font, line, new Vector2(MathF.Floor(list.X + ((list.Width - w) * 0.5f)), y), UiPalette.TextMuted, outline, 1, SmallScale);
            y += 18f;
        }
    }

    private (ColorRgba Fill, ColorRgba Border) FooterColors(int index, bool hover)
    {
        if (!_snapshot.InGuild)
        {
            return hover
                ? (UiPalette.ConfirmHoverFill, UiPalette.ConfirmBorder)
                : (UiPalette.ConfirmFill, UiPalette.ConfirmBorder);
        }

        bool armed = _state.ConfirmLeft > 0f && index == this.FooterButtons - 1;
        if (armed)
        {
            return (UiPalette.DangerFill, UiPalette.DangerBorder);
        }

        return hover
            ? (UiPalette.SlotHoverFill, UiPalette.BorderActive)
            : (UiPalette.SlotFill, UiPalette.BorderSubtle);
    }

    private string FooterLabel(int index)
    {
        if (!_snapshot.InGuild)
        {
            return CreateLabel(_snapshot.CreateCostGold);
        }

        bool disband = _snapshot.MyRank == GuildRank.Leader && index == 1;
        bool armed = _state.ConfirmLeft > 0f && index == this.FooterButtons - 1;
        return armed ? GameText.Get("social.guild.confirm")
            : disband ? GameText.Get("social.guild.disband")
            : GameText.Get("social.guild.leave");
    }

    private bool TryHandleFooter(ISocialSession social, ChatPanelState chat, in RectangleF panel, Vector2 mouse)
    {
        if (_state.ActiveTab == SocialTab.Friends)
        {
            if (SocialPanelLayout.GetFriendsAddButtonRect(in panel).Contains(mouse))
            {
                chat.RestoreInput("/friend ");
                return true;
            }

            return false;
        }

        int buttons = this.FooterButtons;
        for (int i = 0; i < buttons; i++)
        {
            if (!SocialPanelLayout.GetFooterButtonRect(in panel, i, buttons).Contains(mouse))
            {
                continue;
            }

            if (!_snapshot.InGuild)
            {
                // Name and tag are typed on the chat line, which already handles IME and Vietnamese input.
                chat.RestoreInput("/gcreate ");
                return true;
            }

            // The last button (Leave for members and officers, Disband for the leader) needs a second click.
            if (i == buttons - 1 && !_state.ArmOrConfirm())
            {
                return true;
            }

            bool disband = _snapshot.MyRank == GuildRank.Leader && i == 1;
            _ = social.TryGuild(disband ? GuildAction.Disband : GuildAction.Leave, string.Empty);
            return true;
        }

        return false;
    }

    private void OpenRowMenu(int index, Vector2 mouse)
    {
        Span<SocialMenuAction> items = stackalloc SocialMenuAction[8];
        int count;
        string name;
        if (_state.ActiveTab == SocialTab.Friends)
        {
            if (index >= _snapshot.Friends.Count)
            {
                return;
            }

            FriendEntry friend = _snapshot.Friends[index];
            name = friend.Name;
            count = FriendMenu(in friend, _snapshot, items);
        }
        else
        {
            if (index >= _snapshot.Members.Count)
            {
                return;
            }

            GuildMemberEntry member = _snapshot.Members[index];
            name = member.Name;
            count = MemberMenu(in member, _snapshot, _self, items);
        }

        if (count > 0)
        {
            _state.OpenMenu(name, mouse, items[..count]);
        }
    }
}
