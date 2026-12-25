// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World;

/// <summary>What a standing pet is doing with itself.</summary>
public enum PetAct : byte
{
    /// <summary>Nothing of its own: it stands, walks or fights.</summary>
    None = 0,

    /// <summary>It sits, or settles its own way.</summary>
    Sits = 1,

    /// <summary>It shakes the water off.</summary>
    Shakes = 2,
}

/// <summary>A pet's posture and for how long it has held it, in seconds.</summary>
public readonly record struct PetPosture(PetAct Act, float Seconds)
{
    /// <summary>How long a shake lasts, in seconds.</summary>
    public const float ShakeSeconds = 0.8f;
}
