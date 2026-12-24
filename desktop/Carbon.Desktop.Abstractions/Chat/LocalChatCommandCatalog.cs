// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social;

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>
/// Single source of truth for all client-side chat channel switches and social commands (ADR-058 / ADR-060 / ADR-065).
/// Keeps parser routing and chat autocomplete suggestions strictly synchronized.
/// </summary>
public static class LocalChatCommandCatalog
{
    /// <summary>The verb that answers the last whisper.</summary>
    public const string ReplyVerb = "r";

    private static readonly LocalChatCommandDefinition[] s_all =
    [
        new("w", ChatCommandKind.Send, ChatChannel.Whisper, "cmd.syntax.w", ExpectsPlayerFirstArg: true),
        new("whisper", ChatCommandKind.Send, ChatChannel.Whisper, "cmd.syntax.whisper", ExpectsPlayerFirstArg: true),
        new("tell", ChatCommandKind.Send, ChatChannel.Whisper, "cmd.syntax.tell", ExpectsPlayerFirstArg: true),
        new(ReplyVerb, ChatCommandKind.Send, ChatChannel.Whisper, "cmd.syntax.r", ExpectsPlayerFirstArg: false),
        new("n", ChatCommandKind.SwitchChannel, ChatChannel.Nearby, "cmd.syntax.n", ExpectsPlayerFirstArg: false),
        new("nearby", ChatCommandKind.SwitchChannel, ChatChannel.Nearby, "cmd.syntax.nearby", ExpectsPlayerFirstArg: false),
        new("s", ChatCommandKind.SwitchChannel, ChatChannel.Nearby, "cmd.syntax.s", ExpectsPlayerFirstArg: false),
        new("world", ChatCommandKind.SwitchChannel, ChatChannel.World, "cmd.syntax.world", ExpectsPlayerFirstArg: false),
        new("wd", ChatCommandKind.SwitchChannel, ChatChannel.World, "cmd.syntax.wd", ExpectsPlayerFirstArg: false),
        new("g", ChatCommandKind.SwitchChannel, ChatChannel.Guild, "cmd.syntax.g", ExpectsPlayerFirstArg: false),
        new("guild", ChatCommandKind.SwitchChannel, ChatChannel.Guild, "cmd.syntax.guild", ExpectsPlayerFirstArg: false),
        new("p", ChatCommandKind.SwitchChannel, ChatChannel.Party, "cmd.syntax.p", ExpectsPlayerFirstArg: false),
        new("party", ChatCommandKind.SwitchChannel, ChatChannel.Party, "cmd.syntax.party", ExpectsPlayerFirstArg: false),
        new("invite", ChatCommandKind.PartyInvite, ChatChannel.None, "cmd.syntax.invite", ExpectsPlayerFirstArg: true),
        new("pkick", ChatCommandKind.PartyKick, ChatChannel.None, "cmd.syntax.pkick", ExpectsPlayerFirstArg: true),
        new("plead", ChatCommandKind.PartyPromote, ChatChannel.None, "cmd.syntax.plead", ExpectsPlayerFirstArg: true),
        new("pleave", ChatCommandKind.PartyLeave, ChatChannel.None, "cmd.syntax.pleave", ExpectsPlayerFirstArg: false),
        new("pdisband", ChatCommandKind.PartyDisband, ChatChannel.None, "cmd.syntax.pdisband", ExpectsPlayerFirstArg: false),
        new("trust", ChatCommandKind.None, ChatChannel.None, "cmd.syntax.trust", ExpectsPlayerFirstArg: true),
        new("untrust", ChatCommandKind.None, ChatChannel.None, "cmd.syntax.untrust", ExpectsPlayerFirstArg: true),
        new("block", ChatCommandKind.Block, ChatChannel.None, "cmd.syntax.block", ExpectsPlayerFirstArg: true),
        new("unblock", ChatCommandKind.Unblock, ChatChannel.None, "cmd.syntax.unblock", ExpectsPlayerFirstArg: true),
        new("friend", ChatCommandKind.Friend, ChatChannel.None, "cmd.syntax.friend", ExpectsPlayerFirstArg: true),
        new("unfriend", ChatCommandKind.Unfriend, ChatChannel.None, "cmd.syntax.unfriend", ExpectsPlayerFirstArg: true),
        new("gcreate", ChatCommandKind.GuildCreate, ChatChannel.None, "cmd.syntax.gcreate", ExpectsPlayerFirstArg: false),
        new("ginvite", ChatCommandKind.GuildInvite, ChatChannel.None, "cmd.syntax.ginvite", ExpectsPlayerFirstArg: true),
        new("gleave", ChatCommandKind.GuildLeave, ChatChannel.None, "cmd.syntax.gleave", ExpectsPlayerFirstArg: false),
        new("duel", ChatCommandKind.Duel, ChatChannel.None, "cmd.syntax.duel", ExpectsPlayerFirstArg: true),
        new("war", ChatCommandKind.GuildWar, ChatChannel.None, "cmd.syntax.war", ExpectsPlayerFirstArg: false),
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
}
