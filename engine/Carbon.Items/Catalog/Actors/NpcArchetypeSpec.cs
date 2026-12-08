// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Catalog.Actors;

/// <summary>
/// Immutable specification for a friendly town NPC archetype.
/// </summary>
public readonly record struct NpcArchetypeSpec(
    ushort ArchetypeId,
    string Name,
    byte Level,
    float Radius,
    NpcCapabilities Capabilities = NpcCapabilities.None);
