// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Acts;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Simulation.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class WorldCommandExecutorTests
{
    private const ulong Connection = 42UL;

    // No player is in the world, so no command is seen as anything.
    private static PlayerActs NobodyActs() =>
        new(new PlayerRegistry(), new WorldSimulation(), new OutboundTickBuffer(), TestClock.At(1UL), 32f, 30, static (_, _) => { });

    [Fact]
    public async Task Drain_TileAndSlotCommands_DecodeIntoTheirHandlerCallsAndCompleteWithTheOutcome()
    {
        RecordingHandlers handlers = new();
        WorldCommandExecutor executor = new(handlers, NobodyActs());
        WorldCommandQueue queue = new();

        Task<WorldMutationOutcome> place = queue.SubmitAsync(WorldCommandKind.PlaceStructure, Connection, 3, -4, StructureKind.WoodWall, StructureRotation.East).AsTask();
        Task<WorldMutationOutcome> drop = queue.SubmitAsync(WorldCommandKind.DropInventoryItem, Connection, 7, arg2: 5, arg3: 13).AsTask();
        Task<WorldMutationOutcome> split = queue.SubmitAsync(WorldCommandKind.SplitInventorySlot, Connection, 9, 10, 4, 21).AsTask();
        Task<WorldMutationOutcome> sort = queue.SubmitAsync(WorldCommandKind.SortInventory, Connection, 0).AsTask();
        Task<WorldMutationOutcome> destroy = queue.SubmitAsync(WorldCommandKind.DestroyInventoryItem, Connection, 11, arg2: -1, arg3: 22).AsTask();
        Task<WorldMutationOutcome> rest = queue.SubmitAsync(WorldCommandKind.SetResting, Connection, 1).AsTask();
        Task<WorldMutationOutcome> point = queue.SubmitAsync(WorldCommandKind.AllocateCharacterPoint, Connection, (ushort)PointAllocationKind.Skill, 12, 2).AsTask();

        executor.Drain(queue);

        handlers.Calls.Should().Equal(
            "PlaceStructure 42 3 -4 WoodWall East",
            "DropInventoryItem 42 7 5 13",
            "SplitInventorySlot 42 9 10 4 21",
            "SortInventory 42",
            "DestroyInventoryItem 42 11 -1 22",
            "SetResting 42 True",
            "AllocateCharacterPoint 42 Skill 12 2");
        (await place.ConfigureAwait(true)).Should().Be(new WorldMutationOutcome(OpStatus.Ok, 9U), "tile commands report the chunk revision");
        (await drop.ConfigureAwait(true)).Should().Be(new WorldMutationOutcome(OpStatus.Ok, 0U));
        (await split.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        (await sort.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        (await destroy.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        (await rest.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        (await point.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        queue.Count.Should().Be(0);
    }

    [Fact]
    public async Task Drain_BountyCommands_DecodeTheSlotTileAndDay_AndAFrozenBagRefusesOnlyTheClaim()
    {
        RecordingHandlers handlers = new() { Frozen = true };
        WorldCommandExecutor executor = new(handlers, NobodyActs());
        WorldCommandQueue queue = new();

        Task<WorldMutationOutcome> accept = queue.SubmitTileSlotAsync(WorldCommandKind.BountyAccept, Connection, 3, -4, 5, 9).AsTask();
        Task<WorldMutationOutcome> abandon = queue.SubmitTileSlotAsync(WorldCommandKind.BountyAbandon, Connection, 0, 0, 2, 9).AsTask();
        Task<WorldMutationOutcome> claim = queue.SubmitTileSlotAsync(WorldCommandKind.BountyClaim, Connection, 3, -4, 5, 9).AsTask();
        executor.Drain(queue);

        handlers.Calls.Should().Equal("Bounty 42 Accept 5 3 -4 9", "Bounty 42 Abandon 2 0 0 9");
        (await accept.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        (await abandon.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        (await claim.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden, "a claim changes the bag (ADR-059)");
    }

    [Fact]
    public async Task Drain_UpgradeCommand_PassesTheProtectionScrollAndReturnsThePackedReceipt()
    {
        RecordingHandlers handlers = new();
        WorldCommandExecutor executor = new(handlers, NobodyActs());
        WorldCommandQueue queue = new();

        Task<WorldMutationOutcome> upgrade = queue.SubmitAsync(WorldCommandKind.UpgradeInventoryItem, Connection, (ushort)4, (ushort)206).AsTask();
        executor.Drain(queue);

        handlers.Calls.Should().Equal("UpgradeInventoryItem 42 4 206");
        (await upgrade.ConfigureAwait(true)).Should().Be(new WorldMutationOutcome(OpStatus.Ok, 0x1234_5678U), "the enhancement receipt rides in the revision (ADR-024)");
    }

    [Fact]
    public async Task Drain_RepairCommand_DecodesSlotItemStepsAndVenueAndReturnsThePackedReceipt()
    {
        RecordingHandlers handlers = new();
        WorldCommandExecutor executor = new(handlers, NobodyActs());
        WorldCommandQueue queue = new();

        Task<WorldMutationOutcome> repair = queue.SubmitAsync(WorldCommandKind.RepairItem, Connection, 37, 3, 4, (ushort)RepairVenue.Blacksmith).AsTask();
        executor.Drain(queue);

        handlers.Calls.Should().Equal("RepairItem 42 37 3 4 Blacksmith");
        (await repair.ConfigureAwait(true)).Should().Be(new WorldMutationOutcome(OpStatus.Ok, 0x0000_0304U), "the repair receipt rides in the revision (ADR-028)");
    }

    [Fact]
    public async Task Drain_EnchantCommand_DecodesSlotItemActionScrollAndLine()
    {
        RecordingHandlers handlers = new();
        WorldCommandExecutor executor = new(handlers, NobodyActs());
        WorldCommandQueue queue = new();

        // ADR-052: Arg2 packs the action (low byte) and the line (high byte); Arg3 is the scroll.
        Task<WorldMutationOutcome> enchant = queue.SubmitAsync(WorldCommandKind.EnchantItem, Connection, 38, 17, (int)EnchantAction.Reroll | (2 << 8), 252).AsTask();
        executor.Drain(queue);

        handlers.Calls.Should().Equal("EnchantItem 42 38 17 Reroll 252 2");
        (await enchant.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
    }

    [Fact]
    public void Drain_EveryTickWithNothingQueued_AllocatesNothing()
    {
        WorldCommandExecutor executor = new(new RecordingHandlers(), NobodyActs());
        WorldCommandQueue queue = new();
        AllocationResult window = AllocationProbe.Measure(1_000, warmupIterations: 1_000, tick => executor.Drain(queue));

        window.Bytes.Should().Be(0, $"the drain runs at the start of every fixed tick (AGENTS.md rule 4) ({window})");
    }

    [Fact]
    public async Task Drain_DeadPlayer_RefusesEveryCommandButRespawn()
    {
        RecordingHandlers handlers = new() { Dead = true };
        WorldCommandExecutor executor = new(handlers, NobodyActs());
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
        WorldCommandExecutor executor = new(handlers, NobodyActs());
        WorldCommandQueue queue = new();

        Task<WorldMutationOutcome> move = queue.SubmitAsync(WorldCommandKind.MoveInventorySlot, Connection, 1, 2, 0, 17).AsTask();
        Task<WorldMutationOutcome> sort = queue.SubmitAsync(WorldCommandKind.SortInventory, Connection, 0).AsTask();
        Task<WorldMutationOutcome> craft = queue.SubmitAsync(WorldCommandKind.CraftRecipe, Connection, 5, 1).AsTask();
        Task<WorldMutationOutcome> respec = queue.SubmitAsync(WorldCommandKind.CharacterRespec, Connection, 0).AsTask();
        Task<WorldMutationOutcome> hotbar = queue.SubmitAsync(WorldCommandKind.SelectHotbarSlot, Connection, 3).AsTask();
        executor.Drain(queue);

        handlers.Calls.Should().Equal(["SelectHotbarSlot 42 3"], "a bag frozen by an open trade moves nothing (ADR-059)");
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
        WorldCommandExecutor executor = new(handlers, NobodyActs());
        WorldCommandQueue queue = new();

        Task<WorldMutationOutcome> socket = queue.SubmitAsync(WorldCommandKind.SocketItem, Connection, (ushort)1, (ushort)2, 0).AsTask();
        executor.Drain(queue);

        handlers.Calls.Should().BeEmpty("sockets move items and gold while the bag is locked (ADR-093)");
        (await socket.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden);
    }

    [Fact]
    public async Task Drain_SocketCommand_DecodesSlotGemActionAndSocket()
    {
        RecordingHandlers handlers = new();
        WorldCommandExecutor executor = new(handlers, NobodyActs());
        WorldCommandQueue queue = new();

        Task<WorldMutationOutcome> socket = queue.SubmitAsync(WorldCommandKind.SocketItem, Connection, 4, 9, (byte)SocketAction.Remove | (1 << 8)).AsTask();
        executor.Drain(queue);

        handlers.Calls.Should().Equal(["SocketItem 42 Remove 4 1 9"]);
        (await socket.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
    }

    [Fact]
    public void Execute_UnknownKind_IsInvalidAndCallsNothing()
    {
        RecordingHandlers handlers = new();
        WorldCommandExecutor executor = new(handlers, NobodyActs());
        WorldCommand unknown = new((WorldCommandKind)250, Connection, 0, 0, StructureKind.None, StructureRotation.North, 0, 0, 0, 0, null!);

        executor.Execute(unknown).Should().Be(new WorldMutationOutcome(OpStatus.Invalid, 0U));
        handlers.Calls.Should().BeEmpty();
    }

    private sealed class RecordingHandlers : IWorldCommandTarget
    {
        public List<string> Calls { get; } = [];

        public WorldMutationOutcome TryHarvestProp(ulong connectionId, int tileX, int tileY) => this.Tile($"HarvestProp {connectionId} {tileX} {tileY}");

        public WorldMutationOutcome TryPlaceStructure(ulong connectionId, int tileX, int tileY, StructureKind structureType, StructureRotation rotation, bool requireBuildTool = false) =>
            this.Tile($"PlaceStructure {connectionId} {tileX} {tileY} {structureType} {rotation}");

        public WorldMutationOutcome TryPlaceStructureBatch(ulong connectionId, (int X, int Y)[] tiles, StructureKind structureType, StructureRotation rotation, bool requireBuildTool = false) =>
            this.Tile($"PlaceStructureBatch {connectionId} {tiles.Length} {structureType} {rotation}");

        public WorldMutationOutcome TryDemolishStructure(ulong connectionId, int tileX, int tileY) => this.Tile($"DemolishStructure {connectionId} {tileX} {tileY}");

        public WorldMutationOutcome TryRepairStructure(ulong connectionId, int tileX, int tileY) => this.Tile($"RepairStructure {connectionId} {tileX} {tileY}");

        public WorldMutationOutcome TryUninstallStructure(ulong connectionId, int tileX, int tileY) => this.Tile($"UninstallStructure {connectionId} {tileX} {tileY}");

        public WorldMutationOutcome TryToggleDoor(ulong connectionId, int tileX, int tileY) => this.Tile($"ToggleDoor {connectionId} {tileX} {tileY}");

        public WorldMutationOutcome TryToggleNoRoof(ulong connectionId, int tileX, int tileY, bool noRoof) => this.Tile($"ToggleNoRoof {connectionId} {tileX} {tileY} {noRoof}");

        public OpStatus TryUpdateBuildPermission(ulong connectionId, string targetCharacterName, bool allow) => this.Slot($"UpdateBuildPermission {connectionId} {targetCharacterName} {allow}");

        public OpStatus TryPray(ulong connectionId, int tileX, int tileY) => this.Slot($"Pray {connectionId} {tileX} {tileY}");

        public OpStatus TryRenameWaystone(ulong connectionId, int tileX, int tileY, string name) =>
            this.Slot($"RenameWaystone {connectionId} {tileX} {tileY} {name}");

        public OpStatus TrySetResting(ulong connectionId, bool rest) => this.Slot($"SetResting {connectionId} {rest}");

        public OpStatus TrySelectHotbarSlot(ulong connectionId, byte slotIndex) => this.Slot($"SelectHotbarSlot {connectionId} {slotIndex}");

        public OpStatus TryCraftRecipe(ulong connectionId, ushort recipeId, ushort quantity) => this.Slot($"CraftRecipe {connectionId} {recipeId} {quantity}");

        public OpStatus TryMoveInventorySlot(ulong connectionId, ushort fromSlot, ushort toSlot, ushort expectedItemId) =>
            this.Slot($"MoveInventorySlot {connectionId} {fromSlot} {toSlot} {expectedItemId}");

        public WorldMutationOutcome TryEnhanceInventoryItem(ulong connectionId, ushort slotIndex, ushort protectionItemId, uint deterministicRollSeed = 0U) =>
            new(this.Slot($"UpgradeInventoryItem {connectionId} {slotIndex} {protectionItemId}"), 0x1234_5678U);

        public OpStatus TryDropInventoryItem(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId) =>
            this.Slot($"DropInventoryItem {connectionId} {slotIndex} {quantity} {expectedItemId}");

        public OpStatus TrySplitInventorySlot(ulong connectionId, ushort fromSlot, ushort toSlot, ushort quantity, ushort expectedItemId) =>
            this.Slot($"SplitInventorySlot {connectionId} {fromSlot} {toSlot} {quantity} {expectedItemId}");

        public OpStatus TrySortInventory(ulong connectionId) => this.Slot($"SortInventory {connectionId}");

        public OpStatus TryDestroyInventoryItem(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId) =>
            this.Slot($"DestroyInventoryItem {connectionId} {slotIndex} {quantity} {expectedItemId}");

        public WorldMutationOutcome TryRepairItem(ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue) =>
            new(this.Slot($"RepairItem {connectionId} {slotIndex} {expectedItemId} {steps} {venue}"), 0x0000_0304U);

        public WorldMutationOutcome TryEnchantItem(ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex) =>
            new(this.Slot($"EnchantItem {connectionId} {slotIndex} {expectedItemId} {action} {scrollItemId} {lineIndex}"), 0U);

        public WorldMutationOutcome TrySocketItem(ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) =>
            new(this.Slot($"SocketItem {connectionId} {action} {slotIndex} {socketIndex} {gemSlotIndex}"), 0U);

        public OpStatus TryRespawn(ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary) => this.Slot($"Respawn {connectionId}");

        public bool Dead { get; set; }

        public bool IsPlayerDead(ulong connectionId) => this.Dead;

        public bool IsBagFrozen(ulong connectionId) => this.Frozen;

        public bool IsBagLocked(ulong connectionId) => this.Locked;

        public bool Locked { get; set; }

        public bool IsDueling(ulong connectionId) => false;

        public bool Frozen { get; set; }

        public OpStatus TryAllocateCharacterPoint(ulong connectionId, PointAllocationKind kind, ushort targetId, ushort amount) =>
            this.Slot($"AllocateCharacterPoint {connectionId} {kind} {targetId} {amount}");

        public OpStatus TrySkillTraining(ulong connectionId, ulong npcNetworkId, ushort skillId, SkillTrainingOp operation) =>
            this.Slot($"SkillTraining {connectionId} {npcNetworkId} {skillId} {operation}");

        public OpStatus TryEquipSkillSlot(ulong connectionId, byte barSlotIndex, ushort skillId) =>
            this.Slot($"EquipSkillSlot {connectionId} {barSlotIndex} {skillId}");

        public OpStatus TryCreativeSpawnItem(ulong connectionId, ushort itemId, ushort quantity, ushort targetSlot, Carbon.Contracts.Items.CreativeInventoryOp operation) =>
            this.Slot($"CreativeSpawnItem {connectionId} {itemId} {quantity} {targetSlot} {operation}");

        public OpStatus TrySetCreativeFlight(ulong connectionId, bool isFlying) =>
            this.Slot($"SetCreativeFlight {connectionId} {isFlying}");

        public OpStatus TryCharacterRespec(ulong connectionId) =>
            this.Slot($"CharacterRespec {connectionId}");

        public OpStatus TryFarmAction(ulong connectionId, Carbon.Contracts.Maps.FarmActionKind action, int tileX, int tileY) => this.Slot($"Farm {connectionId} {action} {tileX} {tileY}");

        public OpStatus TryFishingCast(ulong connectionId, int tileX, int tileY) => this.Slot($"FishingCast {connectionId} {tileX} {tileY}");

        public OpStatus TryBountyAction(ulong connectionId, BountyActionKind action, byte slotIndex, int tileX, int tileY, int dayNumber) =>
            this.Slot($"Bounty {connectionId} {action} {slotIndex} {tileX} {tileY} {dayNumber}");

        public OpStatus TryAcceptQuest(ulong connectionId) => this.Slot($"AcceptQuest {connectionId}");

        public OpStatus TryTurnInQuest(ulong connectionId, ulong npcNetworkId) => this.Slot($"TurnInQuest {connectionId} {npcNetworkId}");

        public OpStatus TryTrackQuest(ulong connectionId, bool tracked) => this.Slot($"TrackQuest {connectionId} {tracked}");
        public OpStatus TrySkipQuest(ulong connectionId) => this.Slot($"SkipQuest {connectionId}");

        public OpStatus TryFishingReel(ulong connectionId) => this.Slot($"FishingReel {connectionId}");

        public OpStatus TrySeasonExchange(ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity) =>
            this.Slot($"SeasonExchange {connectionId} {keeperNetworkId} {itemId} {quantity}");

        public OpStatus TrySeasonSwitch(ushort season) => this.Slot($"SeasonSwitch {season}");

        public OpStatus TryTreasureAction(ulong connectionId, Carbon.Contracts.Items.TreasureAction action) => this.Slot($"TreasureAction {connectionId} {action}");

        public OpStatus TryPetCommand(ulong connectionId, PetAction action, byte slot, byte bagSlot) =>
            this.Slot($"PetCommand {connectionId} {action} {slot} {bagSlot}");

        private WorldMutationOutcome Tile(string call)
        {
            this.Calls.Add(call);
            return new WorldMutationOutcome(OpStatus.Ok, 9U);
        }

        private OpStatus Slot(string call)
        {
            this.Calls.Add(call);
            return OpStatus.Ok;
        }
    }
}
