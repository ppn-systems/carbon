// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;

namespace Carbon.Application.Chat.Moderation;

/// <summary>
/// Each character's block list and mute as chat applies them (ADR-058), online or not, what the store does not hold yet
/// included.
/// </summary>
public sealed class ChatModerationReader
{
    private readonly ChatModerationBook _moderation;

    internal ChatModerationReader(ChatModerationBook moderation) => _moderation = moderation;

    /// <summary>Gets what counts for a character.</summary>
    /// <param name="characterId">Character id.</param>
    /// <returns>The block list and mute; empty when the character never blocked anyone nor was muted.</returns>
    /// <exception cref="Exception">The saved row had to be read and the store failed.</exception>
    public Task<ChatModerationRecord> ReadAsync(Guid characterId) => _moderation.ReadAsync(characterId);
}
