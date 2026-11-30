// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Worlds;

/// <summary>
/// Describes a static portal / airship balloon connection from one world zone to another (ADR-050).
/// </summary>
public sealed record WorldPortalLink(
    string PortalId,
    int TileX,
    int TileY,
    bool IsSpawnRelative,
    string TargetWorldId,
    string LabelKey);
