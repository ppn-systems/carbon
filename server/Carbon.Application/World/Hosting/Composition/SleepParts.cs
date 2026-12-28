// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Sleep;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes sleeping until dawn of one world (ADR-200).</summary>
internal sealed class SleepParts
{
    public SleepParts(WorldBlueprint built)
    {
        SharedWorldState shared = built.Ground.Shared;
        SleepSurroundings surroundings = new(
            built.Ground.Simulation, built.Ground.Environment, built.Ground.Clock, built.Dependencies.TickRate,
            built.Dependencies.SingleplayerMode, () => Math.Max(shared.ConnectionWorlds.Count - shared.Spectators.Count, built.Ground.Players.Values.Count));
        this.Watch = new(
            built.Gate, built.Ground.Players, surroundings, built.Environment.Rest, new SleepNews(built.Ground.Outbound), built.Ground.Clock,
            built.Dependencies.TickRate);
        this.Requests = new(built.Gate, built.Ground.Players, this.Watch, built.Ground.Commands);
        this.Night = new(
            built.Gate,
            new NightSky(built.Ground.Environment, built.Ground.Clock, built.Dependencies.TickRate, built.Ground.EnvironmentBroadcast),
            new NightBodies(
                built.Ground.Simulation, built.Ground.Players, built.Character.StatusEffects, built.Character.Needs,
                built.Environment.Spoilage, built.Character.Changes),
            built.Station.FurnaceRound,
            built.Hand.PropRegrowth,
            built.Field.FieldNight);
    }

    internal SleepWatch Watch { get; }

    internal SleepRequests Requests { get; }

    internal WorldNight Night { get; }
}
