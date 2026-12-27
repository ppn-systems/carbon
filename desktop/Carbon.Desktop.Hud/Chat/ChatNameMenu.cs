// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Parties;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>The menu on a sender's name: whom it is about, where it stands and its entries.</summary>
/// <param name="canInviteToGuild">Whether the player's rank may invite to the guild now (ADR-060).</param>
internal sealed class ChatNameMenu(Func<bool> canInviteToGuild)
{
    private static readonly ChatMenuEntry s_whisper = new("chat.menu.whisper", false, static p => p.State.BeginWhisper(p.Name));
    private static readonly ChatMenuEntry s_block = new("chat.menu.block", true, static p => _ = p.Session.TrySetBlocked(p.Name, block: true));

    // The server checks distance and state, and answers a refused request in chat.
    private static readonly ChatMenuEntry s_trade = new("player_trade.icon.trade", false, static p =>
    {
        if (p.SenderId != 0UL)
        {
            p.Actions.Trade(p.SenderId);
        }
    });

    private static readonly ChatMenuEntry s_friend = new("social.menu.add_friend", false, static p => p.Actions.Friend(FriendAction.Request, p.Name));
    private static readonly ChatMenuEntry s_party = new("party.icon", false, static p => p.Actions.Party(PartyAction.Invite, p.Name));
    private static readonly ChatMenuEntry s_guild = new("social.menu.invite", false, static p => p.Actions.InviteToGuild(p.Name));
    private static readonly ChatMenuEntry s_report = new("chat.menu.report", true, static p => p.State.BeginReport(p.Name));

    private static readonly ChatMenuEntry[] s_member = [s_whisper, s_block, s_trade, s_friend, s_party, s_report];
    private static readonly ChatMenuEntry[] s_officer = [s_whisper, s_block, s_trade, s_friend, s_party, s_guild, s_report];

    /// <summary>Gets the entries, top to bottom.</summary>
    public IReadOnlyList<ChatMenuEntry> Entries => canInviteToGuild() ? s_officer : s_member;

    /// <summary>Gets the name the menu acts on (empty when closed).</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Gets that player's entity network id (0 when unknown).</summary>
    public ulong SenderId { get; private set; }

    /// <summary>Gets the menu's top-left corner.</summary>
    public Vector2 Anchor { get; private set; }

    /// <summary>Gets whether the menu is open.</summary>
    public bool IsOpen => this.Name.Length > 0;

    /// <summary>Opens the menu on a name.</summary>
    /// <param name="name">The clicked name.</param>
    /// <param name="anchor">The menu's top-left corner.</param>
    /// <param name="senderId">The player's entity network id (0 when unknown).</param>
    public void Open(string name, Vector2 anchor, ulong senderId = 0UL)
    {
        this.Name = name ?? string.Empty;
        this.SenderId = senderId;
        this.Anchor = anchor;
    }

    /// <summary>Closes the menu.</summary>
    public void Close() => this.Name = string.Empty;
}
