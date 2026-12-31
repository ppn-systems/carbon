// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Rendering.World.Shots;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Whose side a shot is on comes from the server, not from the number it flies under (ADR-169).</summary>
public sealed class ShotSideDrawingTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    public async Task A_shot_is_edged_when_the_server_says_it_is_hostile(ushort number)
    {
        using GeometryCapture capture = new();

        RemoteEntityView friendly = await ToldAsync(number, hostile: false).ConfigureAwait(true);
        RemoteEntityView hostile = await ToldAsync(number, hostile: true).ConfigureAwait(true);

        hostile.IsHostile.Should().BeTrue();
        friendly.IsHostile.Should().BeFalse();
        Draw(capture, hostile).Count.Should().BeGreaterThan(Draw(capture, friendly).Count, "the edge and the broken tail");
    }

    private static IReadOnlyList<VertexColor> Draw(GeometryCapture capture, RemoteEntityView shot) =>
        [.. capture.Draw(batch => ProjectileRenderer.Draw(batch, in shot, [], 0f, default))];

    private static async Task<RemoteEntityView> ToldAsync(ushort number, bool hostile)
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);
        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = 900UL,
            Kind = EntityKind.Projectile,
            ArchetypeId = number,
            PositionX = 100f,
            PositionY = 100f,
            VelocityX = 200f,
            Radius = 4f,
            IsHostile = hostile,
        };
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(spawn);
        RemoteEntityView view = session.RemoteEntities.Single();
        await session.DisposeAsync().ConfigureAwait(true);
        return view with { Position = Vector2.Zero };
    }
}
