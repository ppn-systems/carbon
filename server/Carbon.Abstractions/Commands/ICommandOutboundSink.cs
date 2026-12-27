// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Commands;

namespace Carbon.Abstractions.Commands;

/// <summary>
/// Outbound sink delivering authorized slash-command trees and structured command feedback to clients (ADR-065).
/// </summary>
public interface ICommandOutboundSink
{
    /// <summary>Pushes authorized command metadata entries (<c>"name|aliases|syntax"</c>) to <paramref name="connectionId"/>.</summary>
    void SendCommandTree(ulong connectionId, string[] entries);

    /// <summary>Delivers a language-neutral command result or error to <paramref name="connectionId"/>.</summary>
    void SendCommandFeedbackEvent(ulong connectionId, CommandFeedbackCode code, bool isError, string[] args, ulong serverTick);
}
