// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Social.Chat;

namespace Carbon.Abstractions.Chat;

/// <summary>
/// Player chat lines (ADR-058): cleans, rate-limits, masks and routes lines on the World, Nearby, Whisper, Guild and Party
/// channels. Every refusal goes back to the sender as a system notice, so the handlers never reply themselves.
/// Thread-safe: called from network threads.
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
}
