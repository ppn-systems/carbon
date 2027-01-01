// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.World.Fishing;

namespace Carbon.App.Rendering.World.Actors.Poses;

/// <summary>Another angler as they stand, for whoever draws their cast or makes room for it (ADR-153).</summary>
internal static class SeenAngler
{
    /// <summary>Gets whether their rod is in hand, without which nothing of a cast shows.</summary>
    public static bool HoldsRod(IWorldInventoryView inventory, in RemoteEntityView remote, in ActorFooting footing) =>
        CastDirector.HoldsRod(
            ActorMotion.HeldDefinition(inventory, remote.EquippedWeaponId),
            RemoteActorPresenter.IsDead(in remote),
            footing.IsRiding,
            footing.Aboard);

    /// <summary>Gets whether a fish is in the air or held over their head.</summary>
    public static bool HoldsUpCatch(
        IWorldInventoryView inventory, in RemoteEntityView remote, in ActorFooting footing, bool still) =>
        HoldsRod(inventory, in remote, in footing) && SeenCastStory.MomentOf(remote.Cast, still) is CastMoment.Lift or CastMoment.Hold;
}
