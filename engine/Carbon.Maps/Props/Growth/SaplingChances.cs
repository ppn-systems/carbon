// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Props.Growth;

/// <summary>The chances (0..1) that a tree gives back one sapling item.</summary>
/// <param name="Mature">When a mature tree is felled.</param>
/// <param name="Stump">When a stump is dug up.</param>
public readonly record struct SaplingChances(float Mature, float Stump);
