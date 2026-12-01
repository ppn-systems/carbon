// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Graphics.Audio.Voices;

/// <summary>Handle to a started voice (used to move or stop loops). A default handle refers to nothing.</summary>
/// <param name="Slot">Voice slot plus one (zero = none).</param>
/// <param name="Generation">Slot generation at start; a reused slot invalidates the handle.</param>
public readonly record struct AudioVoiceHandle(int Slot, int Generation)
{
    /// <summary>Gets a value indicating whether the handle was ever assigned.</summary>
    public bool IsAssigned => this.Slot > 0;
}
