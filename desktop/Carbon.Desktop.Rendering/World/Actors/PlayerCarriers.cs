// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Actors.Mounts;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>The mount or boat under a player, and which of it lies behind and in front of the figure.</summary>
internal sealed class PlayerCarriers(MountChoreography mounts, BoatChoreography boats)
{
    /// <summary>Gets what carries the player this frame.</summary>
    public Carriage Prepare(in RiderMoment rider, in BoatSailor sailor, ImpactFeelOptions feel, bool fine, float animTime)
    {
        MountScene mounted = mounts.Prepare(in rider, feel, fine, animTime);
        BoatScene boat = boats.Prepare(in sailor, feel, fine, animTime);
        return new Carriage(mounted, boat);
    }

    /// <summary>Draws what lies behind the figure.</summary>
    public static void DrawBehind(GeometryBatch batch, in Carriage carriage, ChunkWorld2D world)
    {
        MountScene mounted = carriage.Mounted;
        BoatScene boat = carriage.Boat;
        if (mounted.Mount is not null)
        {
            MountPresenter.DrawBehind(batch, in mounted);
        }
        else if (boat.Boat is not null)
        {
            BoatPresenter.DrawBehind(batch, in boat, world);
        }
    }

    /// <summary>Draws what lies in front of the figure.</summary>
    public static void DrawFront(GeometryBatch batch, in Carriage carriage, ChunkWorld2D world)
    {
        BoatScene boat = carriage.Boat;
        MountScene mounted = carriage.Mounted;
        BoatPresenter.DrawFront(batch, in boat, world);
        MountPresenter.DrawFront(batch, in mounted);
    }
}
