// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// A flight as another player is told of it (ADR-078, ADR-169): the height travels only in delta rows, also for a flyer
/// who takes no step. Every test runs a real world with two connections.
/// </summary>
public sealed class CreativeModeFlightSightTests
{
    private const float Height = CreativeColliders.FlightVisualHeight;

    // Longer than the last repetition of a change, so nothing is owed any more.
    private const int SettleTicks = 20;

    [Fact]
    public async Task TakeOffAndLanding_WithoutAStep_ReachTheObserverOnTheNextTick()
    {
        using Sight sight = new();

        await sight.FlyAsync(true).ConfigureAwait(true);
        sight.Heights().Should().Equal(Height);

        sight.Settle();
        await sight.FlyAsync(false).ConfigureAwait(true);
        sight.Heights().Should().Equal(0f);
    }

    [Fact]
    public async Task LeavingCreativeMode_WhileHovering_ReachesTheObserverOnTheNextTick()
    {
        using Sight sight = new();
        await sight.FlyAsync(true).ConfigureAwait(true);
        sight.Settle();

        sight.World.Features.CreativeModes.EnforceSingleplayerPolicy(allowCheats: false, GameMode.Survival, null).Should().Be(OpStatus.Ok);
        sight.Step();

        sight.Heights().Should().Equal(0f);
    }

    [Fact]
    public async Task ARestingFlyer_ThatComesIntoView_IsToldOfItsHeight()
    {
        using Sight sight = new();
        await sight.FlyAsync(true).ConfigureAwait(true);
        Vector2 beside = sight.ObserverAt;
        sight.MoveObserver(beside + new Vector2(4000f, 0f));
        sight.Settle();
        sight.Spawned.Clear();

        sight.MoveObserver(beside);
        sight.Step();
        sight.Spawned.Should().Contain(sight.Flyer);

        sight.Step();
        sight.Heights().Should().Equal(Height);

        // Said as often as a change is, against a lost batch, and then no more.
        sight.CountRows(SettleTicks).Should().Be(2);
    }

    [Fact]
    public async Task ARestingFlyer_BesideOneWhoSignsIn_IsToldOfItsHeight()
    {
        using Sight sight = new();
        await sight.FlyAsync(true).ConfigureAwait(true);
        sight.Settle();

        sight.SignInObserver();
        sight.Spawned.Should().Contain(sight.Flyer);

        sight.Step();
        sight.Heights().Should().Equal(Height);
    }

    [Fact]
    public void AStandingPlayer_ThatComesIntoView_OwesNoRow()
    {
        using Sight sight = new();
        Vector2 beside = sight.ObserverAt;
        sight.CountRows(SettleTicks).Should().Be(0);

        sight.MoveObserver(beside + new Vector2(4000f, 0f));
        sight.Settle();
        sight.MoveObserver(beside);

        sight.CountRows(SettleTicks).Should().Be(0);
    }

    // A creative player, the flyer, and another beside it who only looks.
    private sealed class Sight : IDisposable
    {
        private readonly Watcher _watcher = new();
        private readonly TickAllocationHarness _harness;

        public Sight()
        {
            _harness = TickAllocationHarness.Create(players: 2, sink: _watcher.ToWorldSinks());
            this.World.Features.CreativeModes.EnforceSingleplayerPolicy(allowCheats: true, GameMode.Creative, GameMode.Creative)
                .Should().Be(OpStatus.Ok);
            this.Flyer = this.Player(_harness.Connections[0]).Session.PlayerNetworkId;
            _watcher.Flyer = this.Flyer;
            _watcher.Observer = _harness.Connections[1];
            this.Settle();
        }

        public AuthoritativeWorld World => _harness.World;

        public ulong Flyer { get; }

        public List<ulong> Spawned => _watcher.Spawned;

        public Vector2 ObserverAt => this.World.Simulation.Entities.GetTransform(this.Player(_watcher.Observer).Entity).Position;

        /// <summary>Gets the flyer's heights in the rows the observer got in the last tick.</summary>
        public IReadOnlyList<float> Heights() => _watcher.Heights;

        public void Step()
        {
            _watcher.Heights.Clear();
            this.World.StepFixedTick();
        }

        public void Settle()
        {
            for (int i = 0; i < SettleTicks; i++)
            {
                this.Step();
            }
        }

        public int CountRows(int ticks)
        {
            int rows = 0;
            for (int i = 0; i < ticks; i++)
            {
                this.Step();
                rows += _watcher.Heights.Count;
            }

            return rows;
        }

        public async Task FlyAsync(bool flying)
        {
            ValueTask<WorldMutationOutcome> pending = this.World.SubmitCreativeFlightAsync(_harness.Connections[0], flying);
            this.Step();
            (await pending.ConfigureAwait(false)).Status.Should().Be(OpStatus.Ok);
        }

        public void MoveObserver(Vector2 to) =>
            this.World.Simulation.Entities.SetTransform(this.Player(_watcher.Observer).Entity, new Transform2D(to));

        public void SignInObserver()
        {
            Vector2 at = this.ObserverAt;
            _watcher.Observer = 2_000UL;
            CharacterRecord hero = new(
                Guid.NewGuid(), Guid.NewGuid(), "Latecomer", 1, default, at.X, at.Y, 100f, 100f, 0, [], TickAllocationHarness.DefaultClockStart);
            this.World.TryEnterWorld(_watcher.Observer, hero).Status.Should().Be(OpStatus.Ok);
            _watcher.Spawned.Clear();
            this.Step();
        }

        public void Dispose() => _harness.Dispose();

        private PlayerState Player(ulong connectionId)
        {
            this.World.Players.TryGetByConnection(connectionId, out PlayerState? player).Should().BeTrue();
            return player!;
        }
    }

    // What the observer is sent about the flyer.
    private sealed class Watcher : TestSinks
    {
        public ulong Flyer { get; set; }

        public ulong Observer { get; set; }

        public List<float> Heights { get; } = [];

        public List<ulong> Spawned { get; } = [];

        public override void SendEntityEnteredViewEvent(ulong connectionId, in EntitySpawnSnapshot spawn)
        {
            if (connectionId == this.Observer)
            {
                this.Spawned.Add(spawn.NetworkId);
            }
        }

        public override void SendEntityDeltaBatchEvent(
            ulong connectionId, ulong serverTick, uint lastProcessedClientTick, float selfX, float selfY, ReadOnlySpan<EntityDeltaEntry> entries)
        {
            if (connectionId != this.Observer)
            {
                return;
            }

            foreach (EntityDeltaEntry entry in entries)
            {
                if (entry.NetworkId == this.Flyer)
                {
                    this.Heights.Add(entry.JumpHeight);
                }
            }
        }
    }
}
