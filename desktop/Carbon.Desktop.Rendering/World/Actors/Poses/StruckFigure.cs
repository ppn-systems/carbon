// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Rendering.World.Actors.Poses;

/// <summary>The view a struck monster is drawn from.</summary>
internal static class StruckFigure
{
    /// <summary>
    /// Gets that view. A monster the hero's blade has just reached gives way as one struck by others does: the hit window
    /// counted from contact stands in for the session's, which does not count the hero's own hits. With reduced motion the
    /// body still bends to it; only the shove is left out (ADR-179 D11).
    /// </summary>
    public static RemoteEntityView Of(in RemoteEntityView remote, float window) =>
        remote.Kind == EntityKind.Monster && window > remote.HitFlashRemaining ? remote with { HitFlashRemaining = window } : remote;
}
