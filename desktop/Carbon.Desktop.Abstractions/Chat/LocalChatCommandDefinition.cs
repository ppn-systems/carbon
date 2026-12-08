// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>
/// Declarative specification for one local/social slash command shared between <see cref="ChatCommand.Parse"/>
/// and the chat autocomplete catalog (ADR-058 / ADR-065).
/// </summary>
/// <param name="Verb">Lowercase slash command verb (without leading slash).</param>
/// <param name="Kind">Command action kind.</param>
/// <param name="Channel">Target chat channel when <paramref name="Kind"/> switches or sends on a channel.</param>
/// <param name="SyntaxKey">Localization key under <c>[cmd]</c> defining usage syntax.</param>
/// <param name="ExpectsPlayerFirstArg">Whether argument #1 accepts an online player name completion.</param>
public sealed record LocalChatCommandDefinition(
    string Verb,
    ChatCommandKind Kind,
    ChatChannel Channel,
    string SyntaxKey,
    bool ExpectsPlayerFirstArg);
