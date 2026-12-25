// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;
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
    string? AboutKey = null);
