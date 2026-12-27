// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>
/// Declarative specification for one local/social slash command shared between <see cref="ChatCommand.Parse"/>
/// and the chat autocomplete catalog (ADR-058 / ADR-065).
/// </summary>
/// <param name="Verb">Lowercase slash command verb (without leading slash).</param>
/// <param name="Kind">Command action kind.</param>
/// <param name="Channel">Target chat channel when <paramref name="Kind"/> switches or sends on a channel.</param>
/// <param name="Shape">What the command takes (ADR-132).</param>
/// <param name="AboutKey">Localization key of what it does, when the line above the field says it.</param>
public sealed record LocalChatCommandDefinition(
    string Verb,
    ChatCommandKind Kind,
    ChatChannel Channel,
    CommandShape Shape,
    string? AboutKey = null)
{
    /// <summary>
    /// Gets where the message starts in <paramref name="arguments"/>, what follows the verb; -1 while there is none: the
    /// command carries no message, or a whisper's name is still being typed.
    /// </summary>
    public int MessageStart(ReadOnlySpan<char> arguments)
    {
        int start = SkipSpaces(arguments, 0);
        if (this.Verb == LocalChatCommandCatalog.ReplyVerb || this.Kind == ChatCommandKind.SwitchChannel)
        {
            return start;
        }

        if (this.Channel != ChatChannel.Whisper)
        {
            return -1;
        }

        // A whisper's message follows the name of who hears it.
        int space = arguments[start..].IndexOf(' ');
        return space < 0 ? -1 : SkipSpaces(arguments, start + space);
    }

    private static int SkipSpaces(ReadOnlySpan<char> text, int from)
    {
        while (from < text.Length && text[from] == ' ')
        {
            from++;
        }

        return from;
    }
}
