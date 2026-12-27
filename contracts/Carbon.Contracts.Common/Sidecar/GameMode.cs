// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Common.Sidecar;

/// <summary>
/// Authoritative gameplay mode for a character or singleplayer world (ADR-078).
/// </summary>
public enum GameMode : byte
{
    /// <summary>Standard survival progression with resource gathering, vitals, and combat danger.</summary>
    Survival = 0,

    /// <summary>Creative sandbox mode with unlimited item catalog, invulnerability, free instant building, and flight.</summary>
    Creative = 1,
}
