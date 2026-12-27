// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Social.Chat;

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>
/// Chat as the client sees it (ADR-058): sends lines, block changes and offer answers, and queues the lines the server
/// pushed until the UI thread drains them. The server cleans, rate-limits and routes everything.
/// </summary>
public interface IChatSession
{
    /// <summary>Gets the diamonds one World line costs, as the server announced it (0 = free or not yet known).</summary>
    int WorldFeeDiamonds { get; }

    /// <summary>Sends a line.</summary>
    /// <param name="channel">Channel.</param>
    /// <param name="targetName">Whisper target (empty otherwise).</param>
    /// <param name="text">The line.</param>
    /// <returns><see langword="true"/> when the request was sent.</returns>
    bool TrySend(ChatChannel channel, string targetName, string text);

    /// <summary>Blocks or unblocks a player.</summary>
    /// <param name="targetName">Player name.</param>
    /// <param name="block"><see langword="true"/> to block.</param>
    /// <returns><see langword="true"/> when the request was sent.</returns>
    bool TrySetBlocked(string targetName, bool block);

    /// <summary>Answers a system notice offer.</summary>
    /// <param name="noticeId">The offer id.</param>
    /// <param name="accept"><see langword="true"/> for Accept.</param>
    /// <returns><see langword="true"/> when the answer was sent.</returns>
    bool TryAnswer(uint noticeId, bool accept);

    /// <summary>Gets the authorized server commands synced for this session (ADR-065).</summary>
    IReadOnlyList<CommandTreeEntry> AvailableCommands => [];

    /// <summary>Sends a slash command string to the server (<c>0x5006</c>, ADR-065).</summary>
    bool TrySendCommand(string rawCommand) => false;

    /// <summary>Moves the lines received since the last call into <paramref name="output"/> (UI thread).</summary>
    /// <param name="output">Receives the lines, oldest first.</param>
    void DrainIncoming(List<ChatLine> output);
}
