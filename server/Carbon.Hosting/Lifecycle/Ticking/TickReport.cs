// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Hosting.Lifecycle.Ticking;

/// <summary>What the last minute of ticks looked like.</summary>
/// <param name="Count">Ticks measured, at most one minute's worth.</param>
/// <param name="AverageMs">Mean tick time.</param>
/// <param name="P99Ms">The time 99 of 100 ticks stayed under.</param>
/// <param name="MaxMs">The longest tick.</param>
/// <param name="Overruns">Ticks longer than the tick interval.</param>
/// <param name="Lost">Ticks the wall clock asked for that never ran.</param>
internal readonly record struct TickReport(int Count, double AverageMs, double P99Ms, double MaxMs, int Overruns, long Lost);
