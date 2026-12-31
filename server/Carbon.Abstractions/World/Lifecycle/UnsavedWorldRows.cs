// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Lifecycle;

/// <summary>What of a world the stores do not hold yet.</summary>
/// <param name="Characters">Characters whose newest state is not saved.</param>
/// <param name="Chunks">Changed chunks that are not saved.</param>
public readonly record struct UnsavedWorldRows(int Characters, int Chunks);
