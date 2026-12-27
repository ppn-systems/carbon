// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World;

/// <summary>A pet's posture and for how long it has held it, in seconds.</summary>
public readonly record struct PetPosture(PetAct Act, float Seconds)
{
    /// <summary>How long a shake lasts, in seconds.</summary>
    public const float ShakeSeconds = 0.8f;

    /// <summary>How long a pet's gladness lasts, in seconds.</summary>
    public const float GladSeconds = 0.9f;
}
