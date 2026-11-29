// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Simulation.Events;

/// <summary>
/// Non-generic event buffer contract for tick-level clearing without runtime reflection.
/// </summary>
internal interface ISimulationEventBuffer
{
    void Clear();
}
