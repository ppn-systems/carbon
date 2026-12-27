// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Identity.Profiles;

namespace Carbon.Desktop.Abstractions.Identity;

/// <summary>
/// Outcome of probing a server for a unified profile name before signing in (ADR-075).
/// </summary>
/// <param name="Reachable">Whether the encrypted TCP handshake and status query succeeded.</param>
/// <param name="Availability">Authoritative profile availability verdict from the server.</param>
/// <param name="Message">User-facing explanation when entry is blocked or the server is unreachable.</param>
/// <param name="WorldSeed">Deterministic default zone seed from the server.</param>
/// <param name="TileSize">Tile size in world units.</param>
/// <param name="Frequency">Macro terrain frequency.</param>
/// <param name="SpawnX">Public starter spawn X coordinate.</param>
/// <param name="SpawnY">Public starter spawn Y coordinate.</param>
public readonly record struct ProfileStatusOutcome(
    bool Reachable,
    ProfileAvailability Availability,
    string Message = "",
    ulong WorldSeed = 0UL,
    float TileSize = 32f,
    float Frequency = 0.0008f,
    float SpawnX = 0f,
    float SpawnY = 0f);
