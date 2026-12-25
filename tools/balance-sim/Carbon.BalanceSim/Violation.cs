// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>A flagged balance problem.</summary>
/// <param name="Severity">Severity.</param>
/// <param name="Kind">Rule id.</param>
/// <param name="Subject">What it is about.</param>
/// <param name="Detail">What was measured.</param>
internal sealed record Violation(Severity Severity, string Kind, string Subject, string Detail);
