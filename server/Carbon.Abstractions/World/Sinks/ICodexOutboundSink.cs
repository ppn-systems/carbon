// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Codex;
using Carbon.Contracts.Items;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>
/// Outbound sink for Codex snapshots and scalar-only live discovery/kill progress notifications (ADR-079, ISP).
/// </summary>
public interface ICodexOutboundSink
{
    /// <summary>Sends the owning player's full Codex &amp; Cosmetic Wardrobe snapshot.</summary>
    void SendCodexStatus(ulong connectionId, in WorldCodexOutcome snapshot);

    /// <summary>Sends a scalar-only live Codex discovery or kill progress update to the owning player.</summary>
    void SendCodexProgress(
        ulong connectionId,
        CodexProgressKind kind,
        ushort targetId,
        uint newCount,
        ulong unlockedTitleMask,
        ushort newlyUnlockedTitleId);
}
