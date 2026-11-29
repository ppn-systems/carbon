// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;

namespace Carbon.Abstractions.World;

/// <summary>
/// Outcome of an authoritative world mutation returned to handlers without allocating packet wrappers.
/// </summary>
/// <param name="Status">Operation status.</param>
/// <param name="Revision">Updated chunk revision, or zero.</param>
public readonly record struct WorldMutationOutcome(OpStatus Status, uint Revision);
