// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Chat;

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
        int start = input.Length - input.TrimStart(' ').Length;
        if (start == input.Length || input[start] != '/')
        {
            return start;
        }

        int space = input[start..].IndexOf(' ');
        if (space < 0 || !LocalChatCommandCatalog.TryFind(input.Slice(start + 1, space - 1), out LocalChatCommandDefinition spec))
        {
            return -1;
        }

        int arguments = start + space;
        int message = spec.MessageStart(input[arguments..]);
        return message < 0 ? -1 : arguments + message;
    }
}
