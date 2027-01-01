// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Overlays;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>The views a world is drawn from, taken of one world as the composition takes them.</summary>
internal static class WorldViews
{
    public static FigureViews Figures(this IWorldReadModel world) => new(world, world, world, world.Season);

    public static HeroViews Own(this IWorldReadModel world) => new(world, world.Rift);

    public static PlateRoll Roll(this IWorldReadModel world) => new(world.Quests, world, world.Achievements, world);
}
