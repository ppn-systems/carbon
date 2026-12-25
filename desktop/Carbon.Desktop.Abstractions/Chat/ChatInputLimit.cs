// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social;

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>
/// How long the typed line may be (ADR-058), so that what is typed is what is sent: a message holds
/// <see cref="ChatLimits.MaxTextLength"/> letters, not counting the command that carries it (<c>/w name </c>,
/// <c>/g </c>, <c>/r </c>); any other command holds <see cref="ChatLimits.MaxCommandLength"/>.
/// </summary>
public static class ChatInputLimit
{
    /// <summary>From this many letters before the limit the input shows how many are left.</summary>
    public const int WarnWithin = 20;

    /// <summary>Gets the longest the input line may be while it reads <paramref name="input"/>.</summary>
    public static int MaxLength(ReadOnlySpan<char> input)
    {
        int message = MessageStart(input);
        return message < 0 ? ChatLimits.MaxCommandLength : Math.Min(ChatLimits.MaxCommandLength, message + ChatLimits.MaxTextLength);
    }

    // Where the message starts in the line; -1 when the line is a command that carries none.
    private static int MessageStart(ReadOnlySpan<char> input)
    {
        int start = SkipSpaces(input, 0);
        if (start == input.Length || input[start] != '/')
        {
            return start;
        }

        int space = IndexOfSpace(input, start);
        if (space < 0 || !LocalChatCommandCatalog.TryFind(input[(start + 1)..space], out LocalChatCommandDefinition spec))
        {
            return -1;
        }

        int rest = SkipSpaces(input, space);
        if (spec.Verb == LocalChatCommandCatalog.ReplyVerb || spec.Kind == ChatCommandKind.SwitchChannel)
        {
            return rest;
        }

        if (spec.Channel != ChatChannel.Whisper)
        {
            return -1;
        }

        // A whisper's message follows the name of who hears it.
        int afterName = IndexOfSpace(input, rest);
        return afterName < 0 ? -1 : SkipSpaces(input, afterName);
    }

    private static int SkipSpaces(ReadOnlySpan<char> input, int from)
    {
        while (from < input.Length && input[from] == ' ')
        {
            from++;
        }

        return from;
    }

    private static int IndexOfSpace(ReadOnlySpan<char> input, int from)
    {
        int found = input[from..].IndexOf(' ');
        return found < 0 ? -1 : from + found;
    }
}
