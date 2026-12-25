// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps;
using System;
using Carbon.Abstractions.World;
using Carbon.Application.World.Acts;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Entities;

namespace Carbon.Application.World.Commands;

/// <summary>
/// Runs tick-queued world commands (audit SOLID-1, extracted from <see cref="AuthoritativeWorld"/>): decodes each
/// <see cref="WorldCommand"/> into its <see cref="IWorldCommandTarget"/> call. The drain delegate is created once, so
/// draining the queue every tick does not allocate.
/// </summary>
internal sealed class WorldCommandExecutor
{
    private readonly IWorldCommandTarget _handlers;
    private readonly PlayerActs _acts;
    private readonly Func<WorldCommand, WorldMutationOutcome> _execute;

    /// <summary>Initializes a new instance of the <see cref="WorldCommandExecutor"/> class.</summary>
    public WorldCommandExecutor(IWorldCommandTarget handlers, PlayerActs acts)
    {
        _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));
        _acts = acts ?? throw new ArgumentNullException(nameof(acts));
        _execute = this.Execute;
    }

    /// <summary>Runs every command queued when the tick started. Call while holding the world lock.</summary>
    public void Drain(WorldCommandQueue queue)
    {
        ArgumentNullException.ThrowIfNull(queue);
        queue.Drain(_execute);
    }

    /// <summary>
    /// Runs one command; an unknown kind is <see cref="OpStatus.Invalid"/>. A dead player may only respawn: every other
    /// command is <see cref="OpStatus.Forbidden"/> (ADR-031).
    /// </summary>
    public WorldMutationOutcome Execute(WorldCommand command) =>
        (command.Kind != WorldCommandKind.Respawn && _handlers.IsPlayerDead(command.ConnectionId)) ||
        (IsBagCommand(command.Kind) && _handlers.IsBagFrozen(command.ConnectionId)) ||
        ((LeavesCharacter(command.Kind) || command.Kind is WorldCommandKind.SocketItem or WorldCommandKind.QuestTurnIn) && _handlers.IsBagLocked(command.ConnectionId)) ||
        (command.Kind is WorldCommandKind.HarvestProp or WorldCommandKind.CharacterRespec && _handlers.IsDueling(command.ConnectionId))
            ? new WorldMutationOutcome(OpStatus.Forbidden, 0)
            : this.RunAndShow(command);

    // The hand is read first: the last seed or stone leaves it as the command succeeds.
    private WorldMutationOutcome RunAndShow(WorldCommand command)
    {
        ushort held = _acts.HeldItem(command.ConnectionId);
        WorldMutationOutcome outcome = this.Run(command);
        if (outcome.Status == OpStatus.Ok)
        {
            _acts.TellCommand(in command, held);
        }

        return outcome;
    }

    /// <summary>Commands that change the bag, refused while the player's bag is frozen by an open trade (ADR-059).</summary>
    private static bool IsBagCommand(WorldCommandKind kind) => kind is
        WorldCommandKind.CraftRecipe or WorldCommandKind.MoveInventorySlot or WorldCommandKind.UpgradeInventoryItem or
        WorldCommandKind.DropInventoryItem or WorldCommandKind.SplitInventorySlot or WorldCommandKind.SortInventory or
        WorldCommandKind.DestroyInventoryItem or WorldCommandKind.RepairItem or WorldCommandKind.EnchantItem or
        WorldCommandKind.SocketItem or WorldCommandKind.SeasonExchange or WorldCommandKind.CreativeSpawnItem or WorldCommandKind.CharacterRespec or
        WorldCommandKind.FishingCast or WorldCommandKind.FishingReel or WorldCommandKind.QuestTurnIn or
        WorldCommandKind.FarmPlant or WorldCommandKind.FarmWater or WorldCommandKind.FarmHarvest or WorldCommandKind.FarmClear or
        WorldCommandKind.BountyClaim;

    // Commands that move an item between the character and the ground or a structure, which are saved apart from it.
    private static bool LeavesCharacter(WorldCommandKind kind) => kind is
        WorldCommandKind.DropInventoryItem or WorldCommandKind.PlaceStructure or WorldCommandKind.PlaceStructureBatch or
        WorldCommandKind.DemolishStructure or WorldCommandKind.RepairStructure or WorldCommandKind.UninstallStructure;

    private WorldMutationOutcome Farm(WorldCommand command, FarmActionKind action) =>
        new(_handlers.TryFarmAction(command.ConnectionId, action, command.TileX, command.TileY), 0);

    private WorldMutationOutcome Bounty(WorldCommand command, BountyActionKind action) =>
        new(_handlers.TryBountyAction(command.ConnectionId, action, (byte)command.Arg0, command.TileX, command.TileY, command.Arg2), 0);

    private WorldMutationOutcome Run(WorldCommand command) => command.Kind switch
    {
        WorldCommandKind.BountyAccept => this.Bounty(command, BountyActionKind.Accept),
        WorldCommandKind.BountyAbandon => this.Bounty(command, BountyActionKind.Abandon),
        WorldCommandKind.BountyClaim => this.Bounty(command, BountyActionKind.Claim),
        WorldCommandKind.ShrinePray => new(_handlers.TryPray(command.ConnectionId, command.TileX, command.TileY), 0),
        WorldCommandKind.WaystoneRename => command.Payload is string name
            ? new(_handlers.TryRenameWaystone(command.ConnectionId, command.TileX, command.TileY, name), 0)
            : new(OpStatus.Invalid, 0),
        WorldCommandKind.HarvestProp => _handlers.TryHarvestProp(command.ConnectionId, command.TileX, command.TileY),
        WorldCommandKind.PlaceStructure => _handlers.TryPlaceStructure(command.ConnectionId, command.TileX, command.TileY, command.StructureType, command.Rotation, requireBuildTool: true),
        WorldCommandKind.PlaceStructureBatch => command.Payload is (int X, int Y)[] tiles
            ? _handlers.TryPlaceStructureBatch(command.ConnectionId, tiles, command.StructureType, command.Rotation, requireBuildTool: true)
            : new WorldMutationOutcome(OpStatus.Invalid, 0),
        WorldCommandKind.DemolishStructure => _handlers.TryDemolishStructure(command.ConnectionId, command.TileX, command.TileY),
        WorldCommandKind.RepairStructure => _handlers.TryRepairStructure(command.ConnectionId, command.TileX, command.TileY),
        WorldCommandKind.UninstallStructure => _handlers.TryUninstallStructure(command.ConnectionId, command.TileX, command.TileY),
        WorldCommandKind.ToggleDoor => _handlers.TryToggleDoor(command.ConnectionId, command.TileX, command.TileY),
        WorldCommandKind.ToggleNoRoof => _handlers.TryToggleNoRoof(command.ConnectionId, command.TileX, command.TileY, command.Arg0 != 0),
        WorldCommandKind.UpdateBuildPermission => command.Payload is string targetCharacterName
            ? new WorldMutationOutcome(_handlers.TryUpdateBuildPermission(command.ConnectionId, targetCharacterName, command.Arg0 != 0), 0)
            : new WorldMutationOutcome(OpStatus.Invalid, 0),
        WorldCommandKind.SetResting => new(_handlers.TrySetResting(command.ConnectionId, command.Arg0 != 0), 0),
        WorldCommandKind.SelectHotbarSlot => new(_handlers.TrySelectHotbarSlot(command.ConnectionId, (byte)command.Arg0), 0),
        WorldCommandKind.CraftRecipe => new(_handlers.TryCraftRecipe(command.ConnectionId, command.Arg0, command.Arg1), 0),
        WorldCommandKind.MoveInventorySlot => new(_handlers.TryMoveInventorySlot(command.ConnectionId, command.Arg0, command.Arg1, command.Arg3), 0),
        WorldCommandKind.UpgradeInventoryItem => _handlers.TryEnhanceInventoryItem(command.ConnectionId, command.Arg0, command.Arg1),
        WorldCommandKind.DropInventoryItem => new(_handlers.TryDropInventoryItem(command.ConnectionId, command.Arg0, command.Arg2, command.Arg3), 0),
        WorldCommandKind.SplitInventorySlot => new(
            _handlers.TrySplitInventorySlot(command.ConnectionId, command.Arg0, command.Arg1, (ushort)Math.Clamp(command.Arg2, 0, ushort.MaxValue), command.Arg3),
            0),
        WorldCommandKind.SortInventory => new(_handlers.TrySortInventory(command.ConnectionId), 0),
        WorldCommandKind.DestroyInventoryItem => new(_handlers.TryDestroyInventoryItem(command.ConnectionId, command.Arg0, command.Arg2, command.Arg3), 0),
        WorldCommandKind.RepairItem => _handlers.TryRepairItem(command.ConnectionId, command.Arg0, command.Arg1, (byte)command.Arg2, (RepairVenue)command.Arg3),
        WorldCommandKind.EnchantItem => _handlers.TryEnchantItem(
            command.ConnectionId, command.Arg0, command.Arg1, (EnchantAction)(command.Arg2 & 0xFF), command.Arg3, (byte)((command.Arg2 >> 8) & 0xFF)),
        WorldCommandKind.SocketItem => _handlers.TrySocketItem(
            command.ConnectionId, (SocketAction)(command.Arg2 & 0xFF), command.Arg0, (byte)((command.Arg2 >> 8) & 0xFF), command.Arg1),
        WorldCommandKind.AllocateCharacterPoint => new(
            _handlers.TryAllocateCharacterPoint(command.ConnectionId, (PointAllocationKind)command.Arg0, command.Arg1, (ushort)Math.Clamp(command.Arg2, 1, ushort.MaxValue)),
            0),
        WorldCommandKind.SkillTraining => new(
            _handlers.TrySkillTraining(
                command.ConnectionId,
                ((ulong)(uint)command.TileY << 32) | (uint)command.TileX,
                command.Arg0,
                (Carbon.Contracts.Entities.SkillTrainingOp)command.Arg1),
            0),
        WorldCommandKind.EquipSkillSlot => new(
            _handlers.TryEquipSkillSlot(command.ConnectionId, (byte)command.Arg0, command.Arg1),
            0),
        WorldCommandKind.Respawn => new(_handlers.TryRespawn(command.ConnectionId, (Carbon.Contracts.Entities.RespawnMode)command.Arg0), 0),
        WorldCommandKind.CreativeSpawnItem => new(_handlers.TryCreativeSpawnItem(command.ConnectionId, command.Arg0, (ushort)command.Arg2, command.Arg1, (Carbon.Contracts.Items.CreativeInventoryOp)command.Arg3), 0),
        WorldCommandKind.CreativeFlight => new(_handlers.TrySetCreativeFlight(command.ConnectionId, command.Arg0 != 0), 0),
        WorldCommandKind.CharacterRespec => new(_handlers.TryCharacterRespec(command.ConnectionId), 0),
        WorldCommandKind.FishingCast => new(_handlers.TryFishingCast(command.ConnectionId, command.TileX, command.TileY), 0),
        WorldCommandKind.FishingReel => new(_handlers.TryFishingReel(command.ConnectionId), 0),
        WorldCommandKind.FarmPlant => this.Farm(command, FarmActionKind.Plant),
        WorldCommandKind.FarmWater => this.Farm(command, FarmActionKind.Water),
        WorldCommandKind.FarmHarvest => this.Farm(command, FarmActionKind.Harvest),
        WorldCommandKind.FarmClear => this.Farm(command, FarmActionKind.Clear),
        WorldCommandKind.PetCommand => new(_handlers.TryPetCommand(command.ConnectionId, (PetAction)command.Arg0, (byte)command.Arg1, (byte)command.Arg2), 0),
        WorldCommandKind.QuestAccept => new(_handlers.TryAcceptQuest(command.ConnectionId), 0),
        WorldCommandKind.QuestTurnIn => new(_handlers.TryTurnInQuest(command.ConnectionId, ((ulong)(uint)command.TileY << 32) | (uint)command.TileX), 0),
        WorldCommandKind.QuestSkip => new(_handlers.TrySkipQuest(command.ConnectionId), 0),
        WorldCommandKind.QuestTrack => new(_handlers.TryTrackQuest(command.ConnectionId, command.Arg0 != 0), 0),
        WorldCommandKind.SeasonExchange => new(
            _handlers.TrySeasonExchange(
                command.ConnectionId,
                ((ulong)(uint)command.TileY << 32) | (uint)command.TileX,
                command.Arg0,
                command.Arg1),
            0),
        WorldCommandKind.SeasonSwitch => new(_handlers.TrySeasonSwitch(command.Arg0), 0),
        WorldCommandKind.TreasureDig => new(_handlers.TryTreasureAction(command.ConnectionId, (TreasureAction)command.Arg0), 0),
        // Trading runs on TradeService's own queue (drained on the same tick, under the same lock).
        WorldCommandKind.TraderOpen or WorldCommandKind.TraderSellBatch or WorldCommandKind.TraderBuyBatch => new WorldMutationOutcome(OpStatus.Invalid, 0),
        // Furnaces run on FurnaceService's own queue (ADR-053).
        WorldCommandKind.FurnaceOpen or WorldCommandKind.FurnaceTransfer => new WorldMutationOutcome(OpStatus.Invalid, 0),
        // Chests run on ChestService's own queue (ADR-072).
        WorldCommandKind.ChestOpen or WorldCommandKind.ChestTransfer or WorldCommandKind.QuickStack or WorldCommandKind.StorageWatch => new WorldMutationOutcome(OpStatus.Invalid, 0),
        // The guild vault runs on GuildVaultWorldService's own queue (ADR-085).
        WorldCommandKind.GuildVaultOpen or WorldCommandKind.GuildVaultDeposit or WorldCommandKind.GuildVaultWithdraw or
        WorldCommandKind.GuildVaultDonate => new WorldMutationOutcome(OpStatus.Invalid, 0),
        // The auction house runs on AuctionWorldService's own queue (ADR-086).
        WorldCommandKind.AuctionOpen or WorldCommandKind.AuctionCreate or WorldCommandKind.AuctionBuy or
        WorldCommandKind.AuctionCancel or WorldCommandKind.AuctionClaim => new WorldMutationOutcome(OpStatus.Invalid, 0),

        // Mail runs on MailWorldService's own queue (ADR-110).
        WorldCommandKind.MailOpen or WorldCommandKind.MailSend or WorldCommandKind.MailClaim => new WorldMutationOutcome(OpStatus.Invalid, 0),
        // Player-to-player trade runs on PlayerTradeService's own queue (ADR-059).
        WorldCommandKind.PlayerTradeRequest or WorldCommandKind.PlayerTradeRespond or WorldCommandKind.PlayerTradeOffer or
        WorldCommandKind.PlayerTradeCommand => new WorldMutationOutcome(OpStatus.Invalid, 0),
        // Guild wars run on GuildWarService's own queue (ADR-097).
        WorldCommandKind.GuildWarCommand => new WorldMutationOutcome(OpStatus.Invalid, 0),
        // Duels run on DuelService's own queue (ADR-084).
        WorldCommandKind.DuelCommand => new WorldMutationOutcome(OpStatus.Invalid, 0),
        _ => new WorldMutationOutcome(OpStatus.Invalid, 0),
    };
}
