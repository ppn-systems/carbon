// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Social;

namespace Carbon.Abstractions.Chat;

/// <summary>
/// Player chat (ADR-058): cleans, rate-limits, masks and routes lines on the World, Nearby, Whisper and Guild channels,
/// keeps each player's block list, and takes answers to system notice offers. Every refusal goes back to the sender as a
/// system notice, so the handlers never reply themselves. Thread-safe: called from network threads.
/// </summary>
public interface IChatService
{
    /// <summary>Routes one chat line.</summary>
    /// <param name="connectionId">The sender's connection.</param>
    /// <param name="channel">The channel.</param>
    /// <param name="targetName">The whisper target; ignored on other channels.</param>
    /// <param name="text">The line as typed.</param>
    /// <returns>A task that completes when the line was routed or refused.</returns>
    ValueTask SubmitAsync(ulong connectionId, ChatChannel channel, string? targetName, string? text);

    /// <summary>Blocks or unblocks a player by name and saves the list.</summary>
    /// <param name="connectionId">The blocking player's connection.</param>
    /// <param name="targetName">The player to block or unblock.</param>
    /// <param name="block"><see langword="true"/> to block.</param>
    /// <returns>A task that completes when the change was applied.</returns>
    ValueTask SetBlockedAsync(ulong connectionId, string? targetName, bool block);

    /// <summary>Hands an Accept/Decline answer to the feature that made the offer.</summary>
    /// <param name="connectionId">The answering player's connection.</param>
    /// <param name="noticeId">The offer's id.</param>
    /// <param name="accept"><see langword="true"/> for Accept.</param>
    void Answer(ulong connectionId, uint noticeId, bool accept);
}
