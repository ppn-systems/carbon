// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Player.Combat;
using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.World;
using Carbon.Desktop.Networking.World.Building;
using Carbon.Desktop.Networking.World.Chunks;
using Carbon.Desktop.Networking.World.Lifecycle;

namespace Carbon.Desktop.Networking.Session;

/// <summary>The world around the hero: the others, the ground, what is built on it, and the ways into it.</summary>
internal sealed class SessionScene
{
    public FramePictures Pictures { get; }

    public RemoteEntitySession Remotes { get; }

    public RemoteFrameSession RemoteFrames { get; }

    public OtherActsSession OtherActs { get; }

    public CombatHitSession Blows { get; }

    public ConstructionSession Construction { get; }

    public ChunkDeltaFetch ChunkFetch { get; }

    public ChunkSurroundings Surroundings { get; }

    public ZoneWorldSession Zone { get; }

    public MapNews MapNews { get; }

    public RoomComfort Comfort { get; }

    public BuildingRequests Building { get; }

    public EnvironmentSession Sky { get; }

    public WorldArrival Arrival { get; }

    public WorldJourney Journey { get; }

    public WorldEntry Entry { get; }

    public SessionInbox Inbox { get; }

    public SessionScene(SessionCore core, SessionCarried carried, SessionServices services, SessionHero hero)
    {
        ArgumentNullException.ThrowIfNull(core);
        ArgumentNullException.ThrowIfNull(carried);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(hero);
        GameConfigSession data = core.GameData;
        ReplicatedWorld world = core.World;
        LocalAvatar avatar = core.Avatar;
        SessionFeedback feedback = core.Feedback;
        InventoryBag bag = carried.Bag;
        this.Pictures = new FramePictures(world, core.Clock, avatar);
        this.Remotes = new RemoteEntitySession(
            world, avatar, core.Local, core.Clock, core.Correction, this.Pictures, new SpawnedFigures(data.EntityNames, data.Npcs));
        this.RemoteFrames = new RemoteFrameSession(world, avatar, carried.Action, core.Local);
        this.OtherActs = new OtherActsSession(
            world, avatar, data.Items, data.Skills, core.Clock, feedback,
            services.Season.AddFirework);
        OwnBlows ownBlows = new(core.Local.Vitals, carried.Action, feedback, () =>
        {
            if (services.Bounties.Board.HasActiveContract)
            {
                _ = services.Bounties.TryQuery();
            }
        });
        this.Blows = new CombatHitSession(world, avatar, core.Clock, this.Pictures, feedback, ownBlows);
        this.Construction = new ConstructionSession(world, avatar, data.Structures, () => this.Pictures.Views);
        ChunkRingStreamer ring = new();
        this.ChunkFetch = new ChunkDeltaFetch(world, ring, core.Connection, data.Structures, services.Farming.Plots, core.Lifetime.Token);
        this.Surroundings = new ChunkSurroundings(world, ring, avatar, this.Construction, this.ChunkFetch);
        this.Zone = new ZoneWorldSession(
            world, avatar, core.Clock, new ZoneGenerators(data.Structures), hero.Swim, hero.Body, this.Surroundings);
        this.MapNews = new MapNews(world, avatar, this.ChunkFetch, bag, data.Items, feedback);
        this.Comfort = new RoomComfort(world, avatar, data.Structures);
        PlacementChecks placementChecks = new(
            world, data.Structures, data.Items, bag, core.Local.Growth, this.Construction, () => services.WorldBoss.View);
        this.Building = new BuildingRequests(
            world, placementChecks, core.Outbox, core.Commands, carried.Acts, feedback, new BuildPermissionRequest(feedback));
        this.Sky = new EnvironmentSession(core.Clock, world.Gate, services.Farming, core.IsInWorld);
        this.Arrival = new WorldArrival(world, avatar, core.Local, core.Clock, this.Zone, hero.Movement, bag);
        this.Journey = new WorldJourney(world, avatar, core.Clock, this.Zone, core.Partings);
        this.Entry = new WorldEntry(core.Connection, data, core.Partings, this.Arrival, carried.Filling, services.Bounties, core.Roster);
        this.Inbox = new SessionInbox(this.Arrival, this.Journey, this.MapNews, this.Construction, this.ChunkFetch);
    }
}
