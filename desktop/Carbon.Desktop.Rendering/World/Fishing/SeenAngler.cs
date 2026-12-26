// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.World.Actors;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>Another angler as they stand, for whoever draws their cast or makes room for it (ADR-153).</summary>
internal static class SeenAngler
{
    /// <summary>Gets whether their rod is in hand, without which nothing of a cast shows.</summary>
    public static bool HoldsRod(IWorldReadModel world, in RemoteEntityView remote, in ActorFooting footing) =>
        CastDirector.HoldsRod(
            ActorMotion.HeldDefinition(world, remote.EquippedWeaponId),
            RemoteActorPresenter.IsDead(in remote),
            footing.IsRiding,
            footing.Aboard);

    /// <summary>Gets whether a fish is in the air or held over their head.</summary>
    public static bool HoldsUpCatch(
        IWorldReadModel world, in RemoteEntityView remote, in ActorFooting footing, bool still) =>
        HoldsRod(world, in remote, in footing) && SeenCastStory.MomentOf(remote.Cast, still) is CastMoment.Lift or CastMoment.Hold;
}
