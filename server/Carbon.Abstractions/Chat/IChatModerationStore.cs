// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Chat;

/// <summary>Saves each character's chat block list and mute (ADR-058). Chat lines themselves are never stored.</summary>
public interface IChatModerationStore
{
    /// <summary>Loads a character's moderation row.</summary>
    /// <param name="characterId">Character id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The row, or <see langword="null"/> when the character never blocked anyone nor was muted.</returns>
    Task<ChatModerationRecord?> LoadAsync(Guid characterId, CancellationToken ct = default);

    /// <summary>Inserts or replaces a character's moderation row.</summary>
    /// <param name="record">The row.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when saved.</returns>
    Task SaveAsync(ChatModerationRecord record, CancellationToken ct = default);
}
