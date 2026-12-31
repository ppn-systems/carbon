// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Audio.Tracking;

/// <summary>What <see cref="SightMemory"/> says of one who is in sight.</summary>
/// <param name="Slot">Where its owner keeps what is theirs; -1 when there was no room for it.</param>
/// <param name="Here">Whether it was in sight at the look before; otherwise it has just come.</param>
/// <param name="Known">Whether it was remembered; a slot that was not holds what somebody else left there.</param>
internal readonly record struct Sighting(int Slot, bool Here, bool Known)
{
    /// <summary>Gets whether it is remembered at all.</summary>
    public bool IsRemembered => this.Slot >= 0;
}
