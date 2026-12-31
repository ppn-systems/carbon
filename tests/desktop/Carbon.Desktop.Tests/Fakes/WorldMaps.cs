// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;
using Carbon.Graphics.OpenGL.Abstractions;
using NSubstitute;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>The world map's widget and collector over one read model, as the HUD hands them their ports.</summary>
internal static class WorldMaps
{
    internal static WorldMapModalWidget Widget(IGraphicsDevice device, IWorldReadModel world, TimeProvider? time = null) =>
        Timed(new(device, world, world, world.Quests, world.Pose, world.Travel), time);

    /// <summary>For a test of the land alone: every other port is a substitute.</summary>
    internal static WorldMapModalWidget Widget(IGraphicsDevice device, IWorldTerrainView terrain, TimeProvider? time = null) =>
        Timed(
            new(device, terrain, Substitute.For<INpcCapabilityLookup>(), Substitute.For<IQuestSession>(), Substitute.For<IHeroPose>(),
                Substitute.For<ITravelSession>()),
            time);

    // A test that moves no clock keeps the widget's own.
    private static WorldMapModalWidget Timed(WorldMapModalWidget widget, TimeProvider? time)
    {
        if (time is not null)
        {
            widget.Time = time;
        }

        return widget;
    }

    internal static WorldMapMarkCollector Collector(IWorldReadModel world) =>
        new(world, world, world.Quests, world.Pose, world.Travel);
}
