// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Chat.Messages;

/// <summary>The words of a line, which stand between spaces: where Ctrl takes the caret and which word it is in.</summary>
internal static class ChatWords
{
    /// <summary>Gets the start of the word before <paramref name="index"/>.</summary>
    public static int StartBefore(string text, int index)
    {
        int at = index;
        while (at > 0 && text[at - 1] == ' ')
        {
            at--;
        }

        while (at > 0 && text[at - 1] != ' ')
        {
            at--;
        }

        return at;
    }

    /// <summary>Gets the start of the word after <paramref name="index"/>; the length when there is none.</summary>
    public static int StartAfter(string text, int index)
    {
        int at = End(text, index);
        while (at < text.Length && text[at] == ' ')
        {
            at++;
        }

        return at;
    }

    /// <summary>Gets the start of the word <paramref name="index"/> is in or ends; <paramref name="index"/> after a space.</summary>
    public static int Start(string text, int index)
    {
        int at = index;
        while (at > 0 && text[at - 1] != ' ')
        {
            at--;
        }

        return at;
    }

    /// <summary>Gets the end of the word <paramref name="index"/> is in or starts; <paramref name="index"/> before a space.</summary>
    public static int End(string text, int index)
    {
        int at = index;
        while (at < text.Length && text[at] != ' ')
        {
            at++;
        }

        return at;
    }
}
