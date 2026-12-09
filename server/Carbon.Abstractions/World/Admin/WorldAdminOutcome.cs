// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;

namespace Carbon.Abstractions.World.Admin;

/// <summary>
/// Outcome of an administrative tick-queued world action carrying language-neutral result args (ADR-065).
/// </summary>
public readonly record struct WorldAdminOutcome(
    OpStatus Status,
    string Arg0 = "",
    string Arg1 = "",
    string Arg2 = "",
    string Arg3 = "",
    long Count = 0L,
    bool Flag = false)
{
    /// <summary>Convenience failure factory.</summary>
    public static WorldAdminOutcome Failed(OpStatus status, string arg0 = "") => new(status, arg0);
}
