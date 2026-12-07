// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social;

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>
/// A parsed chat input (ADR-058). Commands: <c>/w name [text]</c> (whisper), <c>/n [text]</c> (Nearby),
/// <c>/world [text]</c>, <c>/g [text]</c> (Guild), <c>/block name</c>, <c>/unblock name</c>; friends and guilds (ADR-060):
/// <c>/friend name</c>, <c>/unfriend name</c>, <c>/gcreate guild name TAG</c> (the last word is the tag),
/// <c>/ginvite name</c>, <c>/gleave</c>. A command without text switches the input channel; plain text goes to the
/// current channel.
/// </summary>
/// <param name="Kind">What to do.</param>
/// <param name="Channel">Channel to send on or switch to.</param>
/// <param name="TargetName">Whisper or block target.</param>
/// <param name="Text">Text to send.</param>
public readonly record struct ChatCommand(ChatCommandKind Kind, ChatChannel Channel, string TargetName, string Text)
{
    /// <summary>Parses <paramref name="input"/> typed while the input channel is <paramref name="channel"/>.</summary>
    /// <param name="input">The typed text.</param>
    /// <param name="channel">The current input channel.</param>
    /// <param name="whisperTarget">The current whisper target (used when <paramref name="channel"/> is Whisper).</param>
    /// <returns>The command.</returns>
    public static ChatCommand Parse(string? input, ChatChannel channel, string? whisperTarget)
    {
        string text = (input ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return default;
        }

        if (text[0] != '/')
        {
            return channel == ChatChannel.Whisper && string.IsNullOrEmpty(whisperTarget)
                ? new ChatCommand(ChatCommandKind.Invalid, channel, string.Empty, text)
                : new ChatCommand(ChatCommandKind.Send, channel, channel == ChatChannel.Whisper ? whisperTarget! : string.Empty, text);
        }

        int space = text.IndexOf(' ', StringComparison.Ordinal);
        string verb = (space < 0 ? text[1..] : text[1..space]).ToLowerInvariant();
        string rest = space < 0 ? string.Empty : text[(space + 1)..].Trim();
        switch (verb)
        {
            case "w":
            case "whisper":
            case "tell":
                {
                    int nameEnd = rest.IndexOf(' ', StringComparison.Ordinal);
                    string name = nameEnd < 0 ? rest : rest[..nameEnd];
                    string body = nameEnd < 0 ? string.Empty : rest[(nameEnd + 1)..].Trim();
                    if (name.Length == 0)
                    {
                        return new ChatCommand(ChatCommandKind.Invalid, ChatChannel.Whisper, string.Empty, string.Empty);
                    }

                    return body.Length == 0
                        ? new ChatCommand(ChatCommandKind.SwitchChannel, ChatChannel.Whisper, name, string.Empty)
                        : new ChatCommand(ChatCommandKind.Send, ChatChannel.Whisper, name, body);
                }

            case "n":
            case "nearby":
            case "s":
                return SwitchOrSend(ChatChannel.Nearby, rest);
            case "world":
            case "wd":
                return SwitchOrSend(ChatChannel.World, rest);
            case "g":
            case "guild":
                return SwitchOrSend(ChatChannel.Guild, rest);
            case "block":
            case "unblock":
                {
                    string name = rest.Split(' ', 2)[0];
                    ChatCommandKind kind = verb == "block" ? ChatCommandKind.Block : ChatCommandKind.Unblock;
                    return name.Length == 0
                        ? new ChatCommand(ChatCommandKind.Invalid, channel, string.Empty, string.Empty)
                        : new ChatCommand(kind, channel, name, string.Empty);
                }

            case "friend":
            case "unfriend":
            case "ginvite":
                {
                    string name = rest.Split(' ', 2)[0];
                    ChatCommandKind kind = verb switch
                    {
                        "friend" => ChatCommandKind.Friend,
                        "unfriend" => ChatCommandKind.Unfriend,
                        _ => ChatCommandKind.GuildInvite,
                    };
                    return name.Length == 0
                        ? new ChatCommand(ChatCommandKind.Invalid, channel, string.Empty, string.Empty)
                        : new ChatCommand(kind, channel, name, string.Empty);
                }

            case "gcreate":
                {
                    int tagStart = rest.LastIndexOf(' ');
                    return tagStart <= 0
                        ? new ChatCommand(ChatCommandKind.Invalid, channel, string.Empty, string.Empty)
                        : new ChatCommand(ChatCommandKind.GuildCreate, channel, rest[..tagStart].Trim(), rest[(tagStart + 1)..]);
                }

            case "gleave":
                return new ChatCommand(ChatCommandKind.GuildLeave, channel, string.Empty, string.Empty);

            default:
                return verb.Length == 0
                    ? new ChatCommand(ChatCommandKind.Invalid, channel, string.Empty, text)
                    : new ChatCommand(ChatCommandKind.ServerCommand, channel, string.Empty, text);
        }
    }

    private static ChatCommand SwitchOrSend(ChatChannel channel, string rest) =>
        rest.Length == 0
            ? new ChatCommand(ChatCommandKind.SwitchChannel, channel, string.Empty, string.Empty)
            : new ChatCommand(ChatCommandKind.Send, channel, string.Empty, rest);
}
