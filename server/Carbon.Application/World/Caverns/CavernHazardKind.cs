// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Caverns;

/// <summary>Subterranean floor trap hazard kind triggered on tile overlap (ADR-077).</summary>
internal enum CavernHazardKind : byte
{
    None = 0,
    FloorSpikeTrap = 1,
    ToxicSporeVent = 2,
}
