// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Festivals;
using Carbon.Desktop.Rendering.World.Passes;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Draws the figures that were collected, each when its depth comes.</summary>
internal sealed class FiguresPainter(LoadedArt art, FiguresInView figures, ImpactPresenter impact, FestivalHatPainter hats)
{
    public void DrawOwn(in WorldFrame frame, GeometryBatch batch, int index) =>
        art.Actors.DrawLocalEntity(batch, frame.World, figures.Entities[index], impact, frame.Feel, frame.Downed, frame.Plain, frame.Time);

    public void DrawOther(in WorldFrame frame, GeometryBatch batch, List<PointLight> lights, int index)
    {
        ref readonly RemoteEntityView remote = ref CollectionsMarshal.AsSpan(figures.Remotes)[index];
        RemoteEntityView figure = StruckFigure.Of(in remote, impact.RecoilFor(remote.NetworkId), frame.Feel.ReduceMotion);
        art.Actors.DrawRemoteEntity(batch, frame.World, in figure, impact, frame.Feel, lights, frame.Time, frame.Plain, frame.IsNight);
        hats.DrawCostume(batch, frame.World, in remote);
    }

    public void DrawDying(in WorldFrame frame, GeometryBatch batch, int index) =>
        art.Actors.Dying.Draw(batch, frame.World, index, frame.IsNight, frame.Plain, frame.Time);

    /// <summary>Draws what is being worked, over the work and who works it.</summary>
    public void DrawActs(GeometryBatch batch, RoofCover? cover) => art.Actors.DrawActCells(batch, cover);
}
