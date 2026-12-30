// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Players;

/// <summary>
/// Port for resetting per-connection AoI visibility state after initial world entry or zone transfer replies flush.
/// </summary>
public interface IWorldVisibilityService
{
    /// <summary>
    /// Resets AoI visibility tracking for <paramref name="connectionId"/> so every entity currently in view
    /// re-emits <c>EntityEnteredViewEvent</c> on the next fixed tick.
    /// </summary>
    void RefreshPlayerVisibility(ulong connectionId);
}
