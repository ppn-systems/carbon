// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Props.Growth;

/// <summary>One growth stage of a tree in <c>props.json</c> <c>trees</c> (ADR-040 D1).</summary>
/// <param name="Seconds">Seconds the stage lasts before the tree grows to the next one (0 for mature: it stays).</param>
/// <param name="Durability">Durability of the stage (for young trees: the share of the mature durability, 0..1).</param>
/// <param name="Yield">Wood logs the stage drops when it is felled (or, for a stump, dug up).</param>
public readonly record struct TreeStageRule(float Seconds, float Durability, int Yield);
