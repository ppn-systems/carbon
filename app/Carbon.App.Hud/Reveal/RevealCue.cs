// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.App.Hud.Reveal;

/// <summary>What a frame of a reveal is heard as.</summary>
[Flags]
internal enum RevealCue : byte
{
    None = 0,
    Shake = 1,
    Burst = 2,
    Tick = 4,
    Stop = 8,
    RareStop = 16,
    Rise = 32,
}
