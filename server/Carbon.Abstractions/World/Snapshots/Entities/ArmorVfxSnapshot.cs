// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Snapshots.Entities;

/// <summary>
/// Forge level and packed <c>EnchantGlow</c> of each worn armour piece, replicated to other players so they see the forge
/// sheen and enchant aura on the armour (ADR-055). All zeros means no effect.
/// </summary>
public readonly record struct ArmorVfxSnapshot(
    byte HeadLevel = 0,
    byte HeadGlow = 0,
    byte ChestLevel = 0,
    byte ChestGlow = 0,
    byte LegsLevel = 0,
    byte LegsGlow = 0,
    byte FeetLevel = 0,
    byte FeetGlow = 0);
