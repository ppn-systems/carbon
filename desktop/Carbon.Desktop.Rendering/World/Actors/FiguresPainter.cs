// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Draws the figures that were collected, each when its depth comes.</summary>
internal sealed class FiguresPainter(IFigureArt art, FiguresInView figures, ImpactPresenter impact, FestivalHatPainter hats)
{
    private FigureViews _views;
    private HeroViews _own;
    private ITravelSession _travel = null!;

    /// <summary>Takes what the figures of the frame now drawn are read from.</summary>
    public void Bind(in FigureViews views, in HeroViews own, ITravelSession travel) =>
        (_views, _own, _travel) = (views, own, travel);

    public void DrawOwn(in WorldFrame frame, GeometryBatch batch, int index) =>
        art.Actors.DrawLocalEntity(
            batch, in _views, in _own, _travel, figures.Entities[index], impact,
            new DrawMoment(frame.Feel, frame.Time, frame.Plain, Downed: frame.Downed));

    public void DrawOther(in WorldFrame frame, GeometryBatch batch, List<PointLight> lights, int index)
    {
        ref readonly RemoteEntityView remote = ref CollectionsMarshal.AsSpan(figures.Remotes)[index];
        RemoteEntityView figure = StruckFigure.Of(in remote, impact.RecoilFor(remote.NetworkId));
        art.Actors.DrawRemoteEntity(
            batch, in _views, _own.Combat, in figure, impact, lights, new DrawMoment(frame.Feel, frame.Time, frame.Plain, frame.IsNight));
        hats.DrawCostume(batch, _views.Season, in remote, art.Actors.RemoteHeadSeat);
    }

    public void DrawDying(in WorldFrame frame, GeometryBatch batch, int index) =>
        art.Actors.Dying.Draw(batch, _views.Terrain, index, frame.IsNight, frame.Plain, frame.Time);
}
