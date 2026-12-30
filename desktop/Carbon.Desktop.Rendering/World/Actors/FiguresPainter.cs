// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Draws the figures that were collected, each when its depth comes.</summary>
internal sealed class FiguresPainter(IFigureArt art, FiguresInView figures, ImpactPresenter impact, FestivalHatPainter hats)
{
    public void DrawOwn(in WorldFrame frame, GeometryBatch batch, int index) =>
        art.Actors.DrawLocalEntity(batch, frame.World, figures.Entities[index], impact, frame.Feel, frame.Downed, frame.Plain, frame.Time);

    public void DrawOther(in WorldFrame frame, GeometryBatch batch, List<PointLight> lights, int index)
    {
        ref readonly RemoteEntityView remote = ref CollectionsMarshal.AsSpan(figures.Remotes)[index];
        RemoteEntityView figure = StruckFigure.Of(in remote, impact.RecoilFor(remote.NetworkId));
        art.Actors.DrawRemoteEntity(batch, frame.World, in figure, impact, frame.Feel, lights, frame.Time, frame.Plain, frame.IsNight);
        hats.DrawCostume(batch, frame.World, in remote, art.Actors.RemoteHeadSeat);
    }

    public void DrawDying(in WorldFrame frame, GeometryBatch batch, int index) =>
        art.Actors.Dying.Draw(batch, frame.World, index, frame.IsNight, frame.Plain, frame.Time);
}
