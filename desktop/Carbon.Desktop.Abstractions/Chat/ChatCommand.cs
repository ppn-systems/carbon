// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social;

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>
/// A parsed chat input (ADR-058). Commands are resolved from <see cref="LocalChatCommandCatalog"/>; unrecognised verbs
/// are forwarded to the server as <see cref="ChatCommandKind.ServerCommand"/> (ADR-065).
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
    /// <param name="replyTarget">Who <c>/r</c> answers (empty when nobody has whispered yet).</param>
    /// <returns>The command.</returns>
    public static ChatCommand Parse(string? input, ChatChannel channel, string? whisperTarget, string? replyTarget = null)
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
        ReadOnlySpan<char> verb = space < 0 ? text.AsSpan(1) : text.AsSpan(1, space - 1);
        string rest = space < 0 ? string.Empty : text[(space + 1)..].Trim();

        if (!LocalChatCommandCatalog.TryFind(verb, out LocalChatCommandDefinition spec))
        {
            return verb.IsEmpty
                ? new ChatCommand(ChatCommandKind.Invalid, channel, string.Empty, text)
                : new ChatCommand(ChatCommandKind.ServerCommand, channel, string.Empty, text);
        }

        if (spec.Verb == LocalChatCommandCatalog.ReplyVerb)
        {
            return ParseReply(replyTarget, rest, text);
        }

        if (spec.Channel == ChatChannel.Whisper)
        {
            return ParseWhisper(rest);
        }

        if (spec.Kind == ChatCommandKind.SwitchChannel)
        {
            return SwitchOrSend(spec.Channel, rest);
        }

        if (spec.Kind is ChatCommandKind.Block or ChatCommandKind.Unblock or ChatCommandKind.Friend or ChatCommandKind.Unfriend or ChatCommandKind.GuildInvite or ChatCommandKind.Duel or ChatCommandKind.GuildWar or ChatCommandKind.PartyInvite or ChatCommandKind.PartyKick or ChatCommandKind.PartyPromote)
        {
            return ParseSingleTarget(spec.Kind, channel, rest);
        }

        if (spec.Kind == ChatCommandKind.None)
        {
            // /trust and /untrust: listed for the command help; ChatInput reads them with BuildTrustCommand.
            return new ChatCommand(
                BuildTrustCommand.TryParse(text, out _, out _) ? ChatCommandKind.None : ChatCommandKind.Invalid, channel, string.Empty, string.Empty);
        }

        if (spec.Kind == ChatCommandKind.GuildCreate)
        {
            int tagStart = rest.LastIndexOf(' ');
            return tagStart <= 0
                ? new ChatCommand(ChatCommandKind.Invalid, channel, string.Empty, string.Empty)
                : new ChatCommand(ChatCommandKind.GuildCreate, channel, rest[..tagStart].Trim(), rest[(tagStart + 1)..]);
        }

        if (spec.Kind is ChatCommandKind.PartyLeave or ChatCommandKind.PartyDisband)
        {
            return new ChatCommand(spec.Kind, channel, string.Empty, string.Empty);
        }

        if (spec.Kind == ChatCommandKind.GuildLeave)
        {
            return new ChatCommand(ChatCommandKind.GuildLeave, channel, string.Empty, string.Empty);
        }

        return new ChatCommand(ChatCommandKind.Invalid, channel, string.Empty, text);
    }

    private static ChatCommand ParseWhisper(string rest)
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

    private static ChatCommand ParseReply(string? replyTarget, string body, string typed)
    {
        if (string.IsNullOrEmpty(replyTarget))
        {
            return new ChatCommand(ChatCommandKind.Invalid, ChatChannel.Whisper, string.Empty, typed);
        }

        return body.Length == 0
            ? new ChatCommand(ChatCommandKind.SwitchChannel, ChatChannel.Whisper, replyTarget, string.Empty)
            : new ChatCommand(ChatCommandKind.Send, ChatChannel.Whisper, replyTarget, body);
    }

    private static ChatCommand ParseSingleTarget(ChatCommandKind kind, ChatChannel channel, string rest)
    {
        int space = rest.IndexOf(' ', StringComparison.Ordinal);
        string name = space < 0 ? rest : rest[..space];
        return name.Length == 0
            ? new ChatCommand(ChatCommandKind.Invalid, channel, string.Empty, string.Empty)
            : new ChatCommand(kind, channel, name, string.Empty);
    }

    private static ChatCommand SwitchOrSend(ChatChannel channel, string rest) =>
        rest.Length == 0
            ? new ChatCommand(ChatCommandKind.SwitchChannel, channel, string.Empty, string.Empty)
            : new ChatCommand(ChatCommandKind.Send, channel, string.Empty, rest);
}
