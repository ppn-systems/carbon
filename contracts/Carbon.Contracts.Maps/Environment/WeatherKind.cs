// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps.Environment;

/// <summary>
/// Authoritative world atmospheric weather states synchronized by the server (ADR-065).
/// </summary>
public enum WeatherKind : byte
{
    /// <summary>Clear skies with no precipitation.</summary>
    Clear = 0,

    /// <summary>Steady rain streaks and ground splashes.</summary>
    Rain = 1,

    /// <summary>Heavy storm rain paired with periodic lightning flashes.</summary>
    Thunder = 2,
}
