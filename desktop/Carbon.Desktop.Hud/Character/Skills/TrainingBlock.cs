// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>Why the next rank cannot be trained now.</summary>
internal enum TrainingBlock : byte
{
    None = 0,
    Busy = 1,
    Power = 2,
    Potential = 3,
}
