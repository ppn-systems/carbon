// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;

namespace Carbon.Abstractions.World.Travel;

/// <summary>Result of a waystone command.</summary>
/// <param name="Status">Whether it succeeded.</param>
/// <param name="Entries">The destinations; empty when refused.</param>
public readonly record struct WaystoneListOutcome(OpStatus Status, WaystoneEntry[] Entries)
{
    /// <summary>Gets a refused outcome.</summary>
    public static WaystoneListOutcome Failed(OpStatus status) => new(status, []);
}
