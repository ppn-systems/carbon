// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Codex;
using Carbon.Contracts.Adventures.Codex;

namespace Carbon.Abstractions.World.Sinks.Environment;

/// <summary>
/// Outbound sink for Codex snapshots and scalar-only live discovery/kill progress notifications (ADR-079, ISP).
/// </summary>
public interface ICodexOutboundSink
{
    /// <summary>Sends the owning player's full Codex snapshot.</summary>
    void SendCodexStatus(ulong connectionId, in WorldCodexOutcome snapshot);

    /// <summary>Sends a live Codex discovery or kill progress update (with precomputed Tier-3 drop IDs when unlocked).</summary>
    void SendCodexProgress(
        ulong connectionId,
        CodexProgressKind kind,
        ushort targetId,
        uint newCount,
        ushort[] unlockedDropItemIds);
}
