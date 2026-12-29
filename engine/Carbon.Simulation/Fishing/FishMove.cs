// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Simulation.Fishing;

/// <summary>One move of the fish mark: it eases from where it is to <paramref name="Target"/> over <paramref name="Steps"/>.</summary>
/// <param name="Target">Where on the track the mark ends, <c>0</c> (bottom) to <see cref="FishFightRule.Track"/>.</param>
/// <param name="Steps">Steps the move takes; a move to where the mark already is holds it still.</param>
public readonly record struct FishMove(ushort Target, ushort Steps);
