// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>Violation severity.</summary>
internal enum Severity
{
    /// <summary>Worth a look.</summary>
    Warning = 0,

    /// <summary>Breaks an owner rule (long grind, nothing OP, no tier skipping); CI fails.</summary>
    Critical = 1,
}
