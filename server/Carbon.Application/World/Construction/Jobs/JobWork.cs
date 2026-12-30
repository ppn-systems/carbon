// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Construction.Jobs;

/// <summary>Sends a builder's job to the work of its kind; returns whether the work was applied.</summary>
internal sealed class JobWork(FrameJob frames, TakeDownJob takeDown, RepairJob repair)
{
    // A paused or failed job does no work.
    public bool Advance(PlayerState builder, in BuildActor actor, IMaterialSource materials, float work) => builder.Build.Kind switch
    {
        BuildJobKind.Construct => frames.Advance(builder, actor, materials, work),
        BuildJobKind.Deconstruct => takeDown.Advance(builder.Build, actor, materials, work),
        BuildJobKind.Repair => repair.Advance(builder.Build, actor, work),
        BuildJobKind.None => false,
        _ => false,
    };
}
