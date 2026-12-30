// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Acts;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class WorldCommandExecutorTests
{
    private const ulong Connection = 42UL;

    // No player is in the world, so no command is seen as anything.
    private static PlayerActs NobodyActs()
    {
        OutboundTickBuffer outbound = new();
        return new(new PlayerRegistry(), outbound, TestClock.At(1UL), 30, new Onlookers(new SpatialAoiTracker(), outbound));
    }

    private static CommandActs NobodyShows() => new(NobodyActs(), new PlayerRegistry(), new WorldSimulation(), 32f);

    private static WorldCommandExecutor Executor(RecordingHandlers handlers) => new(handlers, NobodyActs(), NobodyShows(), handlers);

    [Fact]
    public async Task Drain_Command_RunsItsHandlerAndCompletesWithItsOutcome()
    {
        RecordingHandlers handlers = new();
        WorldCommandExecutor executor = Executor(handlers);
        WorldCommandQueue queue = new();

        Task<WorldMutationOutcome> place = queue.SubmitAsync(WorldCommandKind.PlaceStructure, Connection, 3, -4, StructureKind.WoodWall, StructureRotation.East).AsTask();
        executor.Drain(queue);

        handlers.Calls.Should().Equal("PlaceStructure 42");
        (await place.ConfigureAwait(true)).Should().Be(new WorldMutationOutcome(OpStatus.Ok, 9U), "what the handler answers reaches the caller");
        queue.Count.Should().Be(0);
    }

    [Fact]
    public async Task Drain_BountyCommands_AFrozenBagRefusesOnlyTheClaim()
    {
        RecordingHandlers handlers = new() { Frozen = true };
        WorldCommandExecutor executor = Executor(handlers);
        WorldCommandQueue queue = new();

        Task<WorldMutationOutcome> accept = queue.SubmitTileSlotAsync(WorldCommandKind.BountyAccept, Connection, 3, -4, 5, 9).AsTask();
        Task<WorldMutationOutcome> claim = queue.SubmitTileSlotAsync(WorldCommandKind.BountyClaim, Connection, 3, -4, 5, 9).AsTask();
        executor.Drain(queue);

        handlers.Calls.Should().Equal("BountyAccept 42");
        (await accept.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        (await claim.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden, "a claim changes the bag (ADR-059)");
    }

    [Fact]
    public void Drain_EveryTickWithNothingQueued_AllocatesNothing()
    {
        WorldCommandExecutor executor = Executor(new RecordingHandlers());
        WorldCommandQueue queue = new();
        AllocationResult window = AllocationProbe.Measure(1_000, warmupIterations: 1_000, tick => executor.Drain(queue));

        window.Bytes.Should().Be(0, $"the drain runs at the start of every fixed tick (AGENTS.md rule 4) ({window})");
    }

    [Fact]
    public async Task Drain_DeadPlayer_RefusesEveryCommandButRespawn()
    {
        RecordingHandlers handlers = new() { Dead = true };
        WorldCommandExecutor executor = Executor(handlers);
        WorldCommandQueue queue = new();

        Task<WorldMutationOutcome> sort = queue.SubmitAsync(WorldCommandKind.SortInventory, Connection, 0).AsTask();
        Task<WorldMutationOutcome> harvest = queue.SubmitAsync(WorldCommandKind.HarvestProp, Connection, 3, -4, StructureKind.None, StructureRotation.North).AsTask();
        Task<WorldMutationOutcome> buy = queue.SubmitAsync(WorldCommandKind.CraftRecipe, Connection, 5, 1).AsTask();
        Task<WorldMutationOutcome> respawn = queue.SubmitAsync(WorldCommandKind.Respawn, Connection, 0).AsTask();
        executor.Drain(queue);

        handlers.Calls.Should().Equal(["Respawn 42"], "a dead player can do nothing but ask to respawn (ADR-031)");
        (await sort.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden);
        (await harvest.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden);
        (await buy.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden);
        (await respawn.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task Drain_BagFrozenByATrade_RefusesBagCommandsOnly()
    {
        RecordingHandlers handlers = new() { Frozen = true };
        WorldCommandExecutor executor = Executor(handlers);
        WorldCommandQueue queue = new();

        Task<WorldMutationOutcome> move = queue.SubmitAsync(WorldCommandKind.MoveInventorySlot, Connection, 1, 2, 0, 17).AsTask();
        Task<WorldMutationOutcome> sort = queue.SubmitAsync(WorldCommandKind.SortInventory, Connection, 0).AsTask();
        Task<WorldMutationOutcome> craft = queue.SubmitAsync(WorldCommandKind.CraftRecipe, Connection, 5, 1).AsTask();
        Task<WorldMutationOutcome> respec = queue.SubmitAsync(WorldCommandKind.CharacterRespec, Connection, 0).AsTask();
        Task<WorldMutationOutcome> hotbar = queue.SubmitAsync(WorldCommandKind.SelectHotbarSlot, Connection, 3).AsTask();
        executor.Drain(queue);

        handlers.Calls.Should().Equal(["SelectHotbarSlot 42"], "a bag frozen by an open trade moves nothing (ADR-059)");
        (await move.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden);
        (await sort.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden);
        (await craft.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden);
        (await respec.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden);
        (await hotbar.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task Drain_BagLockedByADuelOrVaultCommit_RefusesSocketing()
    {
        RecordingHandlers handlers = new() { Locked = true };
        WorldCommandExecutor executor = Executor(handlers);
        WorldCommandQueue queue = new();

        Task<WorldMutationOutcome> socket = queue.SubmitAsync(WorldCommandKind.SocketItem, Connection, (ushort)1, (ushort)2, 0).AsTask();
        executor.Drain(queue);

        handlers.Calls.Should().BeEmpty("sockets move items and gold while the bag is locked (ADR-093)");
        (await socket.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden);
    }

    [Fact]
    public void Execute_UnknownKind_IsInvalidAndCallsNothing()
    {
        RecordingHandlers handlers = new();
        WorldCommandExecutor executor = Executor(handlers);
        WorldCommand unknown = new((WorldCommandKind)250, Connection, 0, 0, StructureKind.None, StructureRotation.North, 0, 0, 0, 0);

        executor.Execute(unknown).Should().Be(new WorldMutationOutcome(OpStatus.Invalid, 0U));
        handlers.Calls.Should().BeEmpty();
    }

    [Fact]
    public void Constructor_TwoHandlersNamingOneKind_Throws()
    {
        RecordingHandlers handlers = new();

        FluentActions.Invoking(() => new WorldCommandExecutor(handlers, NobodyActs(), NobodyShows(), handlers, handlers)).Should().Throw<InvalidOperationException>();
    }

    private sealed class RecordingHandlers : IWorldCommandHandler, ICommandGates
    {
        private static readonly WorldCommandKind[] s_every = Enum.GetValues<WorldCommandKind>();

        public List<string> Calls { get; } = [];

        public ReadOnlySpan<WorldCommandKind> Kinds => s_every;

        public bool Dead { get; set; }

        public bool Locked { get; set; }

        public bool Frozen { get; set; }

        public bool IsPlayerDead(ulong connectionId) => this.Dead;

        public bool IsBagFrozen(ulong connectionId) => this.Frozen;

        public bool IsBagLocked(ulong connectionId) => this.Locked;

        public bool IsDueling(ulong connectionId) => false;

        public WorldMutationOutcome Run(in WorldCommand command)
        {
            this.Calls.Add($"{command.Kind} {command.ConnectionId}");
            return new WorldMutationOutcome(OpStatus.Ok, 9U);
        }
    }
}
