// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Worlds;

/// <summary>Static NPC placement inside a hand-crafted map (ADR-050).</summary>
public sealed record HandCraftedNpcPlacement(
    ushort ArchetypeId,
    string? TraderProfileId,
    byte RoleIndex,
    int TileX,
    int TileY);
