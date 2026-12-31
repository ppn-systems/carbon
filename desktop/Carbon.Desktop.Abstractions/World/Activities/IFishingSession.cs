// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Abstractions.World.Activities;

/// <summary>The player's own fishing line (ADR-083) and the contest on it (ADR-208).</summary>
public interface IFishingSession
{
    /// <summary>Gets the line in the water, or how the last cast ended.</summary>
    FishingView View { get; }

    /// <summary>Gets the contest as this client plays it.</summary>
    FishFightView Fight { get; }

    /// <summary>
    /// Plays the contest on by one frame; does nothing without one. <paramref name="held"/> is whether the primary action is
    /// held in the world.
    /// </summary>
    void Advance(float seconds, bool held);
}
