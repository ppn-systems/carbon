// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Discovery;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Host.Composition;
using Carbon.Host.Configuration;
using Carbon.Host.Lifecycle;
using Carbon.Host.Networking;
using Carbon.Testing;
using Carbon.Infrastructure.Configuration;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What a local world itself does differently while its door is open (ADR-203 D4).</summary>
public sealed class LanDoorWorldTests : IDisposable
{
    private const ulong Connection = 9603UL;

    private readonly string _root = Directory.CreateTempSubdirectory("carbon-door-").FullName;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task TheCalls_GoOutOnlyWhileTheDoorIsOpen()
    {
        Dictionary<string, string> env = new()
        {
            ["CARBON_DB_PROVIDER"] = "sqlite",
            ["CARBON_DB_CONNECTION"] = $"Data Source={Path.Combine(_root, "world.db")}",
        };
        ServerLaunch launch = LaunchReader.Read(new HostRuntimeOptions(), env.GetValueOrDefault, ["--singleplayer"]);
        using HostStores stores = await StoreStep.OpenAsync(launch).ConfigureAwait(true);
        HostWorlds worlds = WorldStep.Create(
            new HostSettings(launch, OperationsOptions.FromEnvironment(static _ => null)), ContentStep.Load(launch, NullLogger.Instance),
            stores, await EntropyStep.LoadAsync(stores, launch).ConfigureAwait(true), WireStep.Create(NullLoggerFactory.Instance),
            NullLogger.Instance);
        TimerClock clock = new(DateTimeOffset.UnixEpoch);
        int calls = 0;
        using CountingWire wire = new(() => calls++);
        using WorldCaller caller = new(static () => new LanCall(1, "Valley", 57210, 1, 8), wire, clock, NullLogger.Instance);
        GuestFarewell farewell = new(
            new SessionCloser(worlds.Wire.Transports, NullLogger.Instance), worlds.Directory, worlds.Directory.Operator);
        LocalNetworkControl control = new(worlds.Seats, worlds.Door, farewell, caller, static _ => { }, NullLogger.Instance);

        clock.Advance(LanCall.Interval);
        calls.Should().Be(0, "a shut world is silent");
        control.Open();
        clock.Advance(LanCall.Interval);
        calls.Should().Be(2);
        control.Close();
        clock.Advance(LanCall.Interval);
        calls.Should().Be(2, "closing stops the calls");
        control.Open();
        control.End();
        clock.Advance(LanCall.Interval);

        calls.Should().Be(3, "a host that ends calls no more");
    }

    [Fact]
    public async Task TheGroundOfArrival_IsClosedToBuilding_OnlyWhileTheDoorIsOpen()
    {
        Dictionary<string, string> env = new()
        {
            ["CARBON_DB_PROVIDER"] = "sqlite",
            ["CARBON_DB_CONNECTION"] = $"Data Source={Path.Combine(_root, "world.db")}",
        };
        ServerLaunch launch = LaunchReader.Read(new HostRuntimeOptions(), env.GetValueOrDefault, ["--singleplayer"]);
        using HostStores stores = await StoreStep.OpenAsync(launch).ConfigureAwait(true);
        HostWorlds worlds = WorldStep.Create(
            new HostSettings(launch, OperationsOptions.FromEnvironment(static _ => null)), ContentStep.Load(launch, NullLogger.Instance),
            stores, await EntropyStep.LoadAsync(stores, launch).ConfigureAwait(true), WireStep.Create(NullLoggerFactory.Instance),
            NullLogger.Instance);
        // The default world is a city where nobody builds; the Overworld is where the ground of arrival matters.
        AuthoritativeWorld world = worlds.Directory.Worlds.First(static w => w.WorldKind == WorldKind.Overworld);
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        world.TryEnterWorld(Connection, new CharacterRecord(
            Guid.NewGuid(), Guid.NewGuid(), "Mason", 1, default, spawn.X, spawn.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
            Flags: CharacterTraits.StarterLoadoutGranted)).Status.Should().Be(OpStatus.Ok);
        (int x, int y) = world.SpawnTile;
        world.Chunks.UpdateAroundPosition(spawn, chunkRadius: 2, evictionRadius: 8);
        OpStatus Build() => world.TryPlaceStructure(Connection, x + 1, y, StructureKind.WoodWall).Status;

        Build().Should().NotBe(OpStatus.Forbidden, "the owner alone builds where they like");

        worlds.Seats.Open();
        Build().Should().Be(OpStatus.Forbidden, "nobody can be walled in while others may arrive");

        _ = worlds.Seats.Shut();
        Build().Should().NotBe(OpStatus.Forbidden);
    }

    private sealed class CountingWire(Action sent) : IWorldCallWire
    {
        public void Send(ReadOnlySpan<byte> datagram) => sent();

        public void Dispose()
        {
        }
    }
}
