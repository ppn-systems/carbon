// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Defence;

namespace Carbon.Desktop.Abstractions.World.Views;

/// <summary>The base defence battle the local player takes part in, or its result (ADR-096), as the server last said.</summary>
/// <param name="Phase">Running, or how it ended; <see cref="DefencePhase.None"/> shows nothing.</param>
/// <param name="Wave">Running wave, from 1.</param>
/// <param name="WaveCount">Waves of a battle.</param>
/// <param name="MonstersLeft">Battle monsters alive.</param>
/// <param name="PostPercent">Durability left of the guard post, in percent.</param>
/// <param name="Seconds">Seconds until the next wave.</param>
public readonly record struct DefenceView(DefencePhase Phase, byte Wave, byte WaveCount, ushort MonstersLeft, byte PostPercent, ushort Seconds)
{
    /// <summary>Gets whether there is something to show.</summary>
    public bool IsVisible => this.Phase != DefencePhase.None;

    /// <summary>Gets whether the battle is still running.</summary>
    public bool IsActive => this.Phase == DefencePhase.Active;
}
