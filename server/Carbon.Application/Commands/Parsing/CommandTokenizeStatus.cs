// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.Commands.Parsing;

/// <summary>Result classification for <see cref="CommandTokenizer.Tokenize(string?)"/> (ADR-065).</summary>
public enum CommandTokenizeStatus : byte
{
    /// <summary>Input tokenized cleanly.</summary>
    Ok = 0,

    /// <summary>Input contained only whitespace or a bare slash.</summary>
    Empty = 1,

    /// <summary>Input exceeded <see cref="Contracts.Social.Chat.ChatLimits.MaxCommandLength"/>.</summary>
    TooLong = 2,

    /// <summary>Input ended inside an unclosed double-quoted argument.</summary>
    UnclosedQuote = 3,
}
