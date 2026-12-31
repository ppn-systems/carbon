// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Flight.Moments;

/// <summary>Where the bank of clouds a flight begins behind stands.</summary>
/// <param name="Part">How far it has parted, 0 closed to 1 gone.</param>
/// <param name="Alpha">Its opacity.</param>
internal readonly record struct BankMoment(float Part, float Alpha);
