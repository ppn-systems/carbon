// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Runtime.Lifecycle.Ticking;

/// <summary>What the last minute of ticks looked like.</summary>
/// <param name="Count">Ticks measured, at most one minute's worth.</param>
/// <param name="AverageMs">Mean tick time.</param>
/// <param name="P99Ms">The time 99 of 100 ticks stayed under.</param>
/// <param name="MaxMs">The longest tick.</param>
/// <param name="Overruns">Ticks longer than the tick interval.</param>
/// <param name="Lost">Ticks dropped because the loop was too far behind to catch up.</param>
/// <param name="LateP99Ms">How late 99 of 100 ticks started, at most.</param>
/// <param name="LateMaxMs">The latest start of a tick.</param>
internal readonly record struct TickReport(
    int Count, double AverageMs, double P99Ms, double MaxMs, int Overruns, long Lost, double LateP99Ms, double LateMaxMs);
