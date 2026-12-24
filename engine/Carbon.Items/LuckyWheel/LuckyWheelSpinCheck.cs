// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.LuckyWheel;

/// <summary>Whether a bag can take a spin of the wheel (ADR-082 D4).</summary>
public enum LuckyWheelSpinCheck : byte
{
    /// <summary>The tickets are there and every roll has a slot.</summary>
    Ok = 0,

    /// <summary>The bag holds fewer tickets than the spin costs.</summary>
    MissingTickets = 1,

    /// <summary>Fewer slots are free, after the tickets left, than the spin has rolls.</summary>
    BagFull = 2,
}
