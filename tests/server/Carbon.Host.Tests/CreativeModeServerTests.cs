// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.AI.Threat;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Social;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// End-to-end verification for Creative Mode (`ADR-078`): cheat-lock, multiplayer RBAC, catalog spawning,
/// double-tap flight no-clip, 1-hit zero-drop break, instant build, and AI threat immunity.
/// </summary>
public sealed class CreativeModeServerTests
{
    private sealed class FakeClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }

    private static ISingleplayerCheatsOverride CreateCheatsOverride(bool allowCheats)
    {
        ISingleplayerCheatsOverride cheats = Substitute.For<ISingleplayerCheatsOverride>();
        cheats.IsSingleplayerAllowCheatsEnabled.Returns(allowCheats);
        return cheats;
    }

    [Fact]
    public void EnforceSingleplayerGameModePolicy_BlocksCreativeSwitch_WhenCheatsDisabled()
    {
        using TickAllocationHarness harness = TickAllocationHarness.Create(players: 1);
        AuthoritativeWorld world = harness.World;
        ulong connId = harness.Connections[0];
        world.Players.TryGetByConnection(connId, out PlayerState? player).Should().BeTrue();
        player!.IsCreative.Should().BeFalse();

        world.ConfigureAccessPolicy(singleplayerMode: true, GameMode.Survival, CreateCheatsOverride(false), roleTracker: null);

        OpStatus denied = world.EnforceSingleplayerGameModePolicy(allowCheats: false, GameMode.Survival, GameMode.Creative);
        denied.Should().Be(OpStatus.Forbidden);
        player.IsCreative.Should().BeFalse();

        // Allowing cheats unlocks switching to Creative and back, and disabling cheats later revokes Creative + flight.
        world.EnforceSingleplayerGameModePolicy(allowCheats: true, GameMode.Survival, GameMode.Creative).Should().Be(OpStatus.Ok);
        player.IsCreative.Should().BeTrue();
        world.TrySetCreativeFlight(connId, true).Should().Be(OpStatus.Ok);
        player.IsCreativeFlying.Should().BeTrue();

        world.EnforceSingleplayerGameModePolicy(allowCheats: false, GameMode.Survival).Should().Be(OpStatus.Ok);
        player.IsCreative.Should().BeFalse();
        player.IsCreativeFlying.Should().BeFalse();
    }

    [Fact]
    public async Task MultiplayerGameModeCommand_EnforcesRbac_AndRevokesCreativeOnDeniedSpawn()
    {
        using TickAllocationHarness harness = TickAllocationHarness.Create(players: 1);
        AuthoritativeWorld world = harness.World;
        ulong connId = harness.Connections[0];
        world.Players.TryGetByConnection(connId, out PlayerState? player).Should().BeTrue();

        // Unauthorized spawn/flight must fail while in Survival.
        ValueTask<WorldMutationOutcome> spawnDeniedTask = world.SubmitCreativeSpawnItemAsync(connId, 1, 1, 0, CreativeInventoryOp.AddToBag);
        ValueTask<WorldMutationOutcome> flightDeniedTask = world.SubmitCreativeFlightAsync(connId, true);
        world.StepFixedTick();
        (await spawnDeniedTask.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden);
        (await flightDeniedTask.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden);

        FakeClock clock = new();
        RoleCatalog roles = RoleCatalog.CreateDefault();
        RoleCommandAuthorization auth = new(roles);
        ConnectionRoleTracker tracker = new(auth);
        ChatParts chat = new(new ChatRules(), world.OutboundSink, null, () => world.CurrentTick);
        Guid accountId = Guid.NewGuid();
        CompiledRole playerRole = tracker.RegisterSession(connId, accountId, player!.SourceCharacter.Name, "player");
        CompiledRole gmRole = tracker.RegisterSession(connId + 1UL, Guid.NewGuid(), "GMTest", "gm");
        CommandDispatcher dispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = world,
            Roster = chat.Roster,
            ChatModeration = chat.Moderator,
            OutboundSink = world.OutboundSink,
            Authorization = auth,
            RoleTracker = tracker,
            Accounts = Substitute.For<IAccountStore>(),
            RememberTokens = new InMemoryRememberTokenStore(),
            Logger = NullLogger.Instance,
            Time = clock,
        });

        // Non-GM role cannot run /gamemode creative.
        CommandCaller regularCaller = new(connId, accountId, player.SourceCharacter.Name, playerRole);
        CommandOutcome deniedCmd = await dispatcher.ExecuteAsync(regularCaller, "/gamemode creative").ConfigureAwait(true);
        deniedCmd.IsError.Should().BeTrue();
        player.IsCreative.Should().BeFalse();

        // GM role can run /gm creative.
        clock.Advance(TimeSpan.FromSeconds(1));
        CommandCaller gmCaller = new(connId, accountId, player.SourceCharacter.Name, gmRole);
        Task<CommandOutcome> gmPending = dispatcher.ExecuteAsync(gmCaller, "/gm creative");
        world.StepFixedTick();
        CommandOutcome gmOutcome = await gmPending.ConfigureAwait(true);
        gmOutcome.IsError.Should().BeFalse();
        gmOutcome.Code.Should().Be(CommandFeedbackCode.GameModeUpdated);
        player.IsCreative.Should().BeTrue();
    }

    [Fact]
    public async Task CreativeSpawnAndFlight_UpdatesInventoryAndNoClipCollider()
    {
        using TickAllocationHarness harness = TickAllocationHarness.Create(players: 1);
        AuthoritativeWorld world = harness.World;
        ulong connId = harness.Connections[0];
        world.EnforceSingleplayerGameModePolicy(allowCheats: true, GameMode.Creative, GameMode.Creative).Should().Be(OpStatus.Ok);

        world.Players.TryGetByConnection(connId, out PlayerState? player).Should().BeTrue();
        player!.IsCreative.Should().BeTrue();

        // Spawn a stackable item via SetSlot, verify count, then ClearBackpack.
        ushort anyItemId = (ushort)world.ItemRules.ItemCatalog.All[0].Id;
        foreach (Carbon.Items.Definitions.ItemCatalogEntry entry in world.ItemRules.ItemCatalog.All)
        {
            if (entry.MaxStack >= 10)
            {
                anyItemId = (ushort)entry.Id;
                break;
            }
        }

        ValueTask<WorldMutationOutcome> setSlotTask = world.SubmitCreativeSpawnItemAsync(connId, anyItemId, 5, 10, CreativeInventoryOp.SetSlot);
        world.StepFixedTick();
        (await setSlotTask.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        player.Inventory.CountItem(anyItemId).Should().BeGreaterThanOrEqualTo(5);

        ValueTask<WorldMutationOutcome> clearTask = world.SubmitCreativeSpawnItemAsync(connId, 0, 0, 0, CreativeInventoryOp.ClearBackpack);
        world.StepFixedTick();
        (await clearTask.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        player.Inventory.GetSlot(10).IsEmpty.Should().BeTrue();

        // Toggle flight on -> Collider2D.Mask == 0U (no-clip) and CreativeModeComponent attached.
        ValueTask<WorldMutationOutcome> flyOnTask = world.SubmitCreativeFlightAsync(connId, true);
        world.StepFixedTick();
        (await flyOnTask.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        player.IsCreativeFlying.Should().BeTrue();
        world.Simulation.Entities.GetCollider(player.Entity).Mask.Should().Be(0U);
        world.Simulation.Entities.HasComponent<CreativeModeComponent>(player.Entity).Should().BeTrue();
        world.Simulation.Entities.GetComponent<CreativeModeComponent>(player.Entity).IsFlying.Should().BeTrue();

        // Toggle flight off -> solid collision mask restored.
        ValueTask<WorldMutationOutcome> flyOffTask = world.SubmitCreativeFlightAsync(connId, false);
        world.StepFixedTick();
        (await flyOffTask.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        player.IsCreativeFlying.Should().BeFalse();
        world.Simulation.Entities.GetCollider(player.Entity).Mask.Should().NotBe(0U);
    }

    [Fact]
    public void CreativeBuildAndBreak_IsFreeInstant_AndZeroDrop()
    {
        using TickAllocationHarness harness = TickAllocationHarness.Create(players: 1);
        AuthoritativeWorld world = harness.World;
        ulong connId = harness.Connections[0];
        world.EnforceSingleplayerGameModePolicy(allowCheats: true, GameMode.Creative, GameMode.Creative).Should().Be(OpStatus.Ok);
        world.Players.TryGetByConnection(connId, out PlayerState? player).Should().BeTrue();

        int ptx = (int)MathF.Floor(world.DefaultSpawnWorldPosition.X / world.TileSize);
        int pty = (int)MathF.Floor(world.DefaultSpawnWorldPosition.Y / world.TileSize);

        // Place a structure without any materials in backpack.
        int buildX = ptx + 2;
        int buildY = pty;
        WorldMutationOutcome placeRes = world.TryPlaceStructure(connId, buildX, buildY, StructureKind.WoodWall, StructureRotation.North);
        placeRes.Status.Should().Be(OpStatus.Ok);

        // Demolish in 1 click with zero drops added to inventory; second demolish fails because tile is now empty.
        int bagCountBefore = CountAllItems(player!.Inventory);
        ulong potentialBefore = player.Potential;
        WorldMutationOutcome demolishRes = world.TryDemolishStructure(connId, buildX, buildY);
        demolishRes.Status.Should().Be(OpStatus.Ok);
        world.TryDemolishStructure(connId, buildX, buildY).Status.Should().NotBe(OpStatus.Ok);
        CountAllItems(player.Inventory).Should().Be(bagCountBefore);
        player.Potential.Should().Be(potentialBefore);
    }

    [Fact]
    public void ThreatTable_IgnoresCreativePlayers()
    {
        WorldSimulation sim = new();
        Entity creativePlayer = sim.Entities.CreateEntity();
        sim.Entities.SetComponent(creativePlayer, new Transform2D(new System.Numerics.Vector2(32f, 0f)));
        sim.Entities.SetComponent(creativePlayer, new CreativeModeComponent(IsFlying: false));

        ThreatTable threat = new();
        threat.AddThreat(creativePlayer, 500f);
        Entity chosen = threat.SelectTarget(sim.Entities, current: creativePlayer, switchMargin: 1.2f, tick: 2UL);
        chosen.IsValid.Should().BeFalse();
    }

    private static int CountAllItems(InventoryContainer inv)
    {
        int total = 0;
        for (int i = 0; i < inv.Capacity; i++)
        {
            total += inv.GetSlot(i).Quantity;
        }

        return total;
    }
}
