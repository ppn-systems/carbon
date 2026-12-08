// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.Commands.Parsing;

/// <summary>
/// Parsed result from <see cref="CommandTokenizer"/> containing the canonical lowercase verb and quoted arguments (ADR-065).
/// </summary>
public readonly record struct TokenizedCommand(
    CommandTokenizeStatus Status,
    string Verb,
    string[] Args);
