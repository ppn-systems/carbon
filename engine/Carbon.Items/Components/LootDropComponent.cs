// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Components;

/// <summary>
/// Marks a world entity as ground loot and says when it despawns. What lies there is the server's to know.
/// Unmanaged struct component.
/// </summary>
/// <param name="DespawnAtTick">Simulation tick index after which the loot drop expires (0 for permanent).</param>
public readonly record struct LootDropComponent(ulong DespawnAtTick = 0);
