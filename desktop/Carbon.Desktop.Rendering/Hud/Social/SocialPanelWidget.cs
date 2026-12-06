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
/// The Social panel (ADR-060): one compact card with two tabs, Friends and Guild. Rows are a presence dot, a rank mark
/// and a name; clicking a name opens a menu with what the player may do to them. The Guild tab shows the guild's tag,
/// name and size, and Leave / Disband (two clicks to confirm), or a Create button with the gold cost when the player is
/// in no guild (it opens the chat line with <c>/gcreate </c>). An empty list shows a short muted line on what to do.
/// </summary>
internal sealed class SocialPanelWidget
{
    private const float TextScale = 0.85f;
    private const float SmallScale = UiMetrics.CaptionScale;
    private const float DotRadius = 3.5f;

    private string? _emptyKey;
    private int _emptyVersion = -1;
    private string[] _emptyLines = [];

    private static readonly ColorRgba s_online = new(74, 222, 128, 255);
    private static readonly ColorRgba s_offline = new(100, 110, 125, 255);
    private static readonly ColorRgba s_leader = new(250, 204, 21, 255);
    private static readonly ColorRgba s_officer = new(186, 200, 220, 255);
    private static readonly ColorRgba s_hover = new(255, 255, 255, 22);

    private readonly SocialPanelState _state;
    private SocialSnapshot _snapshot = SocialSnapshot.Empty;
    private string _self = string.Empty;
    private readonly CachedText _friendsTab = new();
    private readonly CachedLabel<int> _guildSize = new();
    private readonly CachedLabel<(string Tag, string Name)> _guildTitle = new();
    private readonly CachedLabel<int> _friendCount = new();

    /// <summary>Initializes a new instance of the <see cref="SocialPanelWidget"/> class.</summary>
    /// <param name="state">The panel state.</param>
    public SocialPanelWidget(SocialPanelState state) => _state = state ?? throw new ArgumentNullException(nameof(state));

    /// <summary>Takes the latest snapshot and the hovered row.</summary>
    /// <param name="social">Friends and guilds.</param>
    /// <param name="selfName">The local character's name.</param>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="mouse">Mouse on the canvas, if over the HUD.</param>
    /// <param name="viewportWidth">Canvas width.</param>
    /// <param name="viewportHeight">Canvas height.</param>
    internal void Update(ISocialSession social, string selfName, float dt, Vector2? mouse, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(social);
        _snapshot = social.Snapshot;
        _self = selfName ?? string.Empty;
        _state.Step(dt);
        _state.HoverRow = -1;
        if (!_state.IsOpen || mouse is not Vector2 m)
        {
            return;
        }

        RectangleF list = SocialPanelLayout.GetListRect(SocialPanelLayout.GetPanelRect(viewportWidth, viewportHeight), this.HasHeader);
        if (list.Contains(m))
        {
            int index = _state.ScrollRows + (int)((m.Y - list.Y) / SocialPanelLayout.RowHeight);
            _state.HoverRow = index < this.RowCount ? index : -1;
        }
    }

    /// <summary>Handles a left click; returns whether the panel used it.</summary>
    /// <param name="social">Friends and guilds.</param>
    /// <param name="chat">The chat panel (whisper, guild creation line).</param>
    /// <param name="mouse">Mouse on the canvas.</param>
    /// <param name="viewportWidth">Canvas width.</param>
    /// <param name="viewportHeight">Canvas height.</param>
    /// <returns><see langword="true"/> when the click hit the panel or its menu.</returns>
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
        if (list.Contains(mouse))
        {
            int index = _state.ScrollRows + (int)((mouse.Y - list.Y) / SocialPanelLayout.RowHeight);
            this.OpenRowMenu(index, mouse);
        }

        return true;
    }

    /// <summary>Scrolls the list when the wheel turns over the panel.</summary>
    /// <param name="slotDelta">Wheel delta (negative = up).</param>
    /// <param name="mouse">Mouse on the canvas.</param>
    /// <param name="viewportWidth">Canvas width.</param>
    /// <param name="viewportHeight">Canvas height.</param>
    /// <returns><see langword="true"/> when the panel used the wheel.</returns>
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

    /// <summary>Gets the menu entries for a friend (ADR-060): whisper when online, invite when the player may invite and the friend is online, remove.</summary>
    /// <param name="friend">The friend.</param>
    /// <param name="snapshot">The player's friends and guild.</param>
    /// <param name="output">Receives the entries; returns how many.</param>
    /// <returns>The number of entries written.</returns>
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
    /// <param name="member">The member.</param>
    /// <param name="snapshot">The player's guild.</param>
    /// <param name="selfName">The local character's name (no entries for oneself).</param>
    /// <param name="output">Receives the entries.</param>
    /// <returns>The number of entries written.</returns>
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

    /// <summary>Draws the card, tabs, rows, footer buttons and menu.</summary>
    internal void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, int viewportWidth, int viewportHeight)
    {
        if (!_state.IsOpen)
        {
            return;
        }

        RectangleF panel = SocialPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        skin.DrawWindow(spriteBatch, in panel, UiPalette.BorderOuter, 236);
        for (int t = 0; t < 2; t++)
        {
            bool active = (SocialTab)t == _state.ActiveTab;
            skin.DrawButton(spriteBatch, SocialPanelLayout.GetTabRect(in panel, (SocialTab)t), active ? UiPalette.SlotSelectedFill : UiPalette.SlotFill, active ? UiPalette.BorderActive : UiPalette.BorderSubtle);
        }

        skin.DrawButton(spriteBatch, SocialPanelLayout.GetCloseRect(in panel), UiPalette.SlotFill, UiPalette.BorderSubtle);
        skin.DrawInset(spriteBatch, SocialPanelLayout.GetListRect(in panel, this.HasHeader), UiPalette.SlotFill, UiPalette.BorderSubtle);
        int buttons = this.FooterButtons;
        for (int i = 0; i < buttons; i++)
        {
            (ColorRgba fill, ColorRgba border) = this.FooterColors(i);
            skin.DrawButton(spriteBatch, SocialPanelLayout.GetFooterButtonRect(in panel, i, buttons), fill, border);
        }

        if (_state.IsMenuOpen)
        {
            skin.DrawCard(spriteBatch, SocialPanelLayout.GetMenuRect(_state.MenuAnchor, _state.MenuItems.Count, viewportWidth, viewportHeight), UiPalette.BorderOuter);
        }
    }

    /// <summary>Draws presence dots, rank marks, the close cross and the coin of the Create button.</summary>
    internal void DrawGeometry(GeometryBatch batch, IVectorArtStore? art, int viewportWidth, int viewportHeight)
    {
        if (!_state.IsOpen)
        {
            return;
        }

        RectangleF panel = SocialPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        RectangleF close = SocialPanelLayout.GetCloseRect(in panel);
        UiGlyphs.DrawClose(batch, in close, UiPalette.TextPrimary);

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
            }

            float cy = row.Y + (row.Height * 0.5f);
            bool online = _state.ActiveTab == SocialTab.Friends ? _snapshot.Friends[index].Online : _snapshot.Members[index].Online;
            batch.FillCircle(new Vector2(row.X + 9f, cy), DotRadius, online ? s_online : s_offline, 12);
            if (_state.ActiveTab == SocialTab.Guild)
            {
                DrawRankMark(batch, _snapshot.Members[index].Rank, new Vector2(row.X + 22f, cy));
            }
        }

        if (_state.ActiveTab == SocialTab.Guild && !_snapshot.InGuild && art is not null && art.TryGetUiIcon("coin", out CompiledItemVectorArt? coin))
        {
            RectangleF button = SocialPanelLayout.GetFooterButtonRect(in panel, 0, 1);
            VectorRigRenderer.DrawItemIcon(batch, coin, new Vector2(button.Right - 50f, button.Y + (button.Height * 0.5f)), 14f);
        }
    }

    /// <summary>Draws the tab labels, names, the guild header, the footer labels and the menu.</summary>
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
            string size = _guildSize.Get(_snapshot.Members.Count, static n => string.Create(CultureInfo.InvariantCulture, $"{n}/{SocialLimits.MaxGuildMembers}"));
            float sizeW = font.MeasureString(size, TextLayoutOptions.Default, SmallScale).Width;
            string title = NineSliceUiSkin.TruncateToWidth(font, _guildTitle.Get((_snapshot.GuildTag, _snapshot.GuildName), static k => $"[{k.Tag}] {k.Name}"), header.Width - sizeW - 8f, TextScale);
            spriteBatch.DrawOutlinedString(font, title, new Vector2(header.X + 2f, header.Y + 4f), ChatLineFormatter.GuildColor, outline, 1, TextScale);
            spriteBatch.DrawOutlinedString(font, size, new Vector2(header.Right - sizeW - 2f, header.Y + 6f), UiPalette.TextMuted, outline, 1, SmallScale);
        }

        RectangleF list = SocialPanelLayout.GetListRect(in panel, this.HasHeader);
        int visible = SocialPanelLayout.VisibleRows(in list);
        float nameX = _state.ActiveTab == SocialTab.Guild ? 32f : 20f;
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
            ColorRgba color = online ? UiPalette.TextPrimary : UiPalette.TextMuted;
            string label = NineSliceUiSkin.TruncateToWidth(font, name, row.Width - nameX - 4f, TextScale);
            spriteBatch.DrawOutlinedString(font, label, new Vector2(row.X + nameX, row.Y + 3f), color, outline, 1, TextScale);
        }

        if (this.RowCount == 0)
        {
            this.DrawEmptyState(spriteBatch, font, in list, outline);
        }

        int buttons = this.FooterButtons;
        for (int i = 0; i < buttons; i++)
        {
            RectangleF button = SocialPanelLayout.GetFooterButtonRect(in panel, i, buttons);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, this.FooterLabel(i), in button, UiPalette.TextPrimary, outline, TextScale);
        }

        if (_state.ActiveTab == SocialTab.Friends)
        {
            string count = _friendCount.Get(_snapshot.Friends.Count, static n => string.Create(CultureInfo.InvariantCulture, $"{n}/{SocialLimits.MaxFriends}"));
            RectangleF footer = SocialPanelLayout.GetFooterButtonRect(in panel, 0, 1);
            float w = font.MeasureString(count, TextLayoutOptions.Default, SmallScale).Width;
            spriteBatch.DrawOutlinedString(font, count, new Vector2(footer.Right - w - 2f, footer.Y + 8f), UiPalette.TextMuted, outline, 1, SmallScale);
        }

        if (_state.IsMenuOpen)
        {
            RectangleF menu = SocialPanelLayout.GetMenuRect(_state.MenuAnchor, _state.MenuItems.Count, viewportWidth, viewportHeight);
            for (int i = 0; i < _state.MenuItems.Count; i++)
            {
                RectangleF item = new(menu.X, menu.Y + 2f + (i * SocialPanelLayout.MenuItemHeight), menu.Width, SocialPanelLayout.MenuItemHeight);
                ColorRgba color = _state.MenuItems[i] is SocialMenuAction.Kick or SocialMenuAction.RemoveFriend ? new ColorRgba(252, 165, 165, 255) : UiPalette.TextPrimary;
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get(MenuKey(_state.MenuItems[i])), in item, color, outline, SmallScale);
            }
        }
    }

    private bool HasHeader => _state.ActiveTab == SocialTab.Guild && _snapshot.InGuild;

    private int RowCount => _state.ActiveTab == SocialTab.Friends ? _snapshot.Friends.Count : _snapshot.Members.Count;

    /// <summary>Friends: none (the count sits in the footer). Guild: Create, or Leave (+ Disband for the leader).</summary>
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
        string label = NineSliceUiSkin.TruncateToWidth(font, text, rect.Width - 4f, SmallScale + 0.06f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, label, in rect, active ? UiPalette.TextWarm : UiPalette.TextPrimary, UiPalette.TextOutline, SmallScale + 0.06f);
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

    // The empty list's hint, split on its line breaks once per key and language.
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

        float y = list.Y + 10f;
        for (int i = 0; i < _emptyLines.Length; i++)
        {
            string line = NineSliceUiSkin.TruncateToWidth(font, _emptyLines[i], list.Width - 12f, SmallScale);
            float w = font.MeasureString(line, TextLayoutOptions.Default, SmallScale).Width;
            spriteBatch.DrawOutlinedString(font, line, new Vector2(MathF.Floor(list.X + ((list.Width - w) * 0.5f)), y), UiPalette.TextMuted, outline, 1, SmallScale);
            y += 16f;
        }
    }

    private (ColorRgba Fill, ColorRgba Border) FooterColors(int index)
    {
        if (!_snapshot.InGuild)
        {
            return (UiPalette.ConfirmFill, UiPalette.ConfirmBorder);
        }

        bool armed = _state.ConfirmLeft > 0f && index == this.FooterButtons - 1;
        return armed ? (UiPalette.DangerFill, UiPalette.DangerBorder) : (UiPalette.SlotFill, UiPalette.BorderSubtle);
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

            // The last button (Leave for members and officers, Disband for the leader) needs a second click. The leader's
            // Leave works only when they are the last member; the server refuses it otherwise.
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
