// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Abstractions.World.Crafting;

/// <summary>The lucky wheel: one spin at a time.</summary>
public interface ILuckyWheelSession
{
    /// <summary>Asks the wheel's keeper for spins; refused while one is on its way.</summary>
    bool TrySpin(ulong npcNetworkId, byte spinCount);

    /// <summary>Gets the last reply.</summary>
    LuckyWheelOutcomeView LastResult { get; }

    /// <summary>Gets whether a spin is on its way.</summary>
    bool IsPending { get; }

    /// <summary>Gets a number that changes with every reply.</summary>
    uint ResultSerial { get; }
}
