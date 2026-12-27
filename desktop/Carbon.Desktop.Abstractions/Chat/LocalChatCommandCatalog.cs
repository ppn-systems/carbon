// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>
/// Single source of truth for all client-side chat channel switches and social commands (ADR-058 / ADR-060 / ADR-065).
/// Keeps parser routing and chat autocomplete suggestions strictly synchronized.
/// </summary>
public static class LocalChatCommandCatalog
{
    /// <summary>The verb that answers the last whisper.</summary>
    public const string ReplyVerb = "r";

    private static readonly CommandShape s_player = Of(Required("player", CommandArgumentKind.Name));
    private static readonly CommandShape s_message = Of(Optional("message", CommandArgumentKind.Text));
    private static readonly CommandShape s_whisper = Of(
        Required("player", CommandArgumentKind.Name), Optional("message", CommandArgumentKind.Text));
    private static readonly CommandShape s_newGuild = Of(
        Required("name", CommandArgumentKind.None), Required("tag", CommandArgumentKind.None));
    private static readonly CommandShape s_guild = Of(Required("guild", CommandArgumentKind.None));

    private static readonly LocalChatCommandDefinition[] s_all =
    [
        new("w", ChatCommandKind.Send, ChatChannel.Whisper, s_whisper),
        new("whisper", ChatCommandKind.Send, ChatChannel.Whisper, s_whisper),
        new("tell", ChatCommandKind.Send, ChatChannel.Whisper, s_whisper),
        new(ReplyVerb, ChatCommandKind.Send, ChatChannel.Whisper, s_message, "cmd.about.r"),
        new("n", ChatCommandKind.SwitchChannel, ChatChannel.Nearby, s_message),
        new("nearby", ChatCommandKind.SwitchChannel, ChatChannel.Nearby, s_message),
        new("s", ChatCommandKind.SwitchChannel, ChatChannel.Nearby, s_message),
        new("world", ChatCommandKind.SwitchChannel, ChatChannel.World, s_message),
        new("wd", ChatCommandKind.SwitchChannel, ChatChannel.World, s_message),
        new("g", ChatCommandKind.SwitchChannel, ChatChannel.Guild, s_message),
        new("guild", ChatCommandKind.SwitchChannel, ChatChannel.Guild, s_message),
        new("p", ChatCommandKind.SwitchChannel, ChatChannel.Party, s_message, "cmd.about.p"),
        new("party", ChatCommandKind.SwitchChannel, ChatChannel.Party, s_message, "cmd.about.party"),
        new("invite", ChatCommandKind.PartyInvite, ChatChannel.None, s_player, "cmd.about.invite"),
        new("pkick", ChatCommandKind.PartyKick, ChatChannel.None, s_player, "cmd.about.pkick"),
        new("plead", ChatCommandKind.PartyPromote, ChatChannel.None, s_player, "cmd.about.plead"),
        new("pleave", ChatCommandKind.PartyLeave, ChatChannel.None, CommandShape.Bare, "cmd.about.pleave"),
        new("pdisband", ChatCommandKind.PartyDisband, ChatChannel.None, CommandShape.Bare, "cmd.about.pdisband"),
        new("trust", ChatCommandKind.None, ChatChannel.None, s_player),
        new("untrust", ChatCommandKind.None, ChatChannel.None, s_player),
        new("block", ChatCommandKind.Block, ChatChannel.None, s_player),
        new("unblock", ChatCommandKind.Unblock, ChatChannel.None, s_player),
        new("friend", ChatCommandKind.Friend, ChatChannel.None, s_player),
        new("unfriend", ChatCommandKind.Unfriend, ChatChannel.None, s_player),
        new("gcreate", ChatCommandKind.GuildCreate, ChatChannel.None, s_newGuild),
        new("ginvite", ChatCommandKind.GuildInvite, ChatChannel.None, s_player),
        new("gleave", ChatCommandKind.GuildLeave, ChatChannel.None, CommandShape.Bare),
        new("duel", ChatCommandKind.Duel, ChatChannel.None, s_player),
        new("war", ChatCommandKind.GuildWar, ChatChannel.None, s_guild),
    ];

    /// <summary>Gets all registered client/social chat commands.</summary>
    public static IReadOnlyList<LocalChatCommandDefinition> All => s_all;

    /// <summary>Finds a local chat command specification matching <paramref name="verb"/> (case-insensitive).</summary>
    public static bool TryFind(ReadOnlySpan<char> verb, out LocalChatCommandDefinition spec)
    {
        for (int i = 0; i < s_all.Length; i++)
        {
            if (verb.Equals(s_all[i].Verb.AsSpan(), StringComparison.OrdinalIgnoreCase))
            {
                spec = s_all[i];
                return true;
            }
        }

        spec = default!;
        return false;
    }

    private static CommandShape Of(params CommandArgument[] arguments) => new([new CommandForm(arguments)]);

    private static CommandArgument Required(string name, CommandArgumentKind kind) => new(name, IsOptional: false, kind, []);

    private static CommandArgument Optional(string name, CommandArgumentKind kind) => new(name, IsOptional: true, kind, []);
}
