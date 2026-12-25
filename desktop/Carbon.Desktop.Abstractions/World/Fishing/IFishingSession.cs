// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Fishing;

/// <summary>The player's own fishing line (ADR-083).</summary>
public interface IFishingSession
{
    /// <summary>Gets the line in the water, or how the last cast ended.</summary>
    FishingView View { get; }
}
