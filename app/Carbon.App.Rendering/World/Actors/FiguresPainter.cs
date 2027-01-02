// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Feedback.NumbersAndImpacts;
using Carbon.App.Rendering.World.Actors.Clouds;
using Carbon.App.Rendering.World.Actors.Poses;
using Carbon.App.Rendering.World.Frame;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.World.Actors;

/// <summary>Draws the figures that were collected, each when its depth comes.</summary>
internal sealed class FiguresPainter(IFigureArt art, FiguresInView figures, ImpactPresenter impact, FestivalHatPainter hats)
{
    public void DrawOwn(
        in WorldFrame frame, GeometryBatch batch, List<PointLight> lights, int index, in FigureViews views, in HeroViews own, ITravelSession travel)
    {
        art.Actors.DrawLocalEntity(
            batch, in views, in own, travel, figures.Entities[index], impact,
            new DrawMoment(frame.Feel, frame.Time, frame.Plain, Downed: frame.Downed, Light: LightOf(in frame)));
        this.KeepMoonlight(in frame, lights, LocalActorPresenter.LocalActorTrackKey);
    }

    public void DrawOther(in WorldFrame frame, GeometryBatch batch, List<PointLight> lights, int index, in FigureViews views, IWorldCombatView combat)
    {
        ref readonly RemoteEntityView remote = ref CollectionsMarshal.AsSpan(figures.Remotes)[index];
        RemoteEntityView figure = StruckFigure.Of(in remote, impact.RecoilFor(remote.NetworkId));
        art.Actors.DrawRemoteEntity(
            batch, in views, combat, in figure, impact, lights, new DrawMoment(frame.Feel, frame.Time, frame.Plain, frame.IsNight, Light: LightOf(in frame)));
        hats.DrawCostume(batch, views.Season, in remote, art.Actors.RemoteHeadSeat);
        this.KeepMoonlight(in frame, lights, figure.NetworkId);
    }

    public void DrawDying(in WorldFrame frame, GeometryBatch batch, int index, IWorldTerrainView terrain) =>
        art.Actors.Dying.Draw(batch, terrain, index, frame.IsNight, frame.Plain, frame.Time);

    // A cloud keeps a little of the moon, or at night it is as dark as the ground.
    private void KeepMoonlight(in WorldFrame frame, List<PointLight> lights, ulong key)
    {
        if (frame.IsNight && art.Actors.Clouds.TryGlow(key, out Vector2 at, out float presence))
        {
            lights.Add(new PointLight(
                at, FlightCloudLook.MoonRadius, FlightCloudLook.Moon, FlightCloudLook.MoonStrength * presence, Coreless: true));
        }
    }

    private static CloudLight LightOf(in WorldFrame frame) => FlightCloudLook.LightOf(frame.Hour, frame.Light.Night, frame.Light.Rain);
}
