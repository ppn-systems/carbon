// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;

namespace Carbon.Application.World.Commands;

/// <summary>
/// The commands of the features whose requests are still methods of the world (<see cref="IWorldCommandTarget"/>). A feature
/// that gets a request class of its own takes its kinds with it.
/// </summary>
internal sealed class TargetWorldCommands(IWorldCommandTarget target) : IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds =>
    [
        WorldCommandKind.BountyAccept,
        WorldCommandKind.BountyAbandon,
        WorldCommandKind.BountyClaim,
        WorldCommandKind.WaystoneRename,
        WorldCommandKind.PlaceStructure,
        WorldCommandKind.PlaceStructureBatch,
        WorldCommandKind.DemolishStructure,
        WorldCommandKind.RepairStructure,
        WorldCommandKind.UninstallStructure,
        WorldCommandKind.ToggleDoor,
        WorldCommandKind.ToggleNoRoof,
        WorldCommandKind.UpdateBuildPermission,
        WorldCommandKind.SetResting,
        WorldCommandKind.SelectHotbarSlot,
        WorldCommandKind.CraftRecipe,
        WorldCommandKind.MoveInventorySlot,
        WorldCommandKind.UpgradeInventoryItem,
        WorldCommandKind.DropInventoryItem,
        WorldCommandKind.SplitInventorySlot,
        WorldCommandKind.SortInventory,
        WorldCommandKind.DestroyInventoryItem,
        WorldCommandKind.RepairItem,
        WorldCommandKind.EnchantItem,
        WorldCommandKind.SocketItem,
        WorldCommandKind.AllocateCharacterPoint,
        WorldCommandKind.SkillTraining,
        WorldCommandKind.EquipSkillSlot,
        WorldCommandKind.Respawn,
        WorldCommandKind.CreativeSpawnItem,
        WorldCommandKind.CreativeFlight,
        WorldCommandKind.CharacterRespec,
        WorldCommandKind.HarvestProp,
        WorldCommandKind.ShrinePray,
        WorldCommandKind.FarmPlant,
        WorldCommandKind.FarmWater,
        WorldCommandKind.FarmHarvest,
        WorldCommandKind.FarmClear,
        WorldCommandKind.PetCommand,
        WorldCommandKind.QuestAccept,
        WorldCommandKind.QuestTurnIn,
        WorldCommandKind.QuestTrack,
        WorldCommandKind.QuestSkip,
        WorldCommandKind.SeasonExchange,
        WorldCommandKind.SeasonSwitch,
        WorldCommandKind.TreasureDig,
    ];

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => command.Kind switch
    {
        WorldCommandKind.BountyAccept => this.Bounty(command, BountyActionKind.Accept),
        WorldCommandKind.BountyAbandon => this.Bounty(command, BountyActionKind.Abandon),
        WorldCommandKind.BountyClaim => this.Bounty(command, BountyActionKind.Claim),
        WorldCommandKind.WaystoneRename => command.Payload is string name
            ? new(target.TryRenameWaystone(command.ConnectionId, command.TileX, command.TileY, name), 0)
            : new(OpStatus.Invalid, 0),
        WorldCommandKind.PlaceStructure => target.TryPlaceStructure(command.ConnectionId, command.TileX, command.TileY, command.StructureType, command.Rotation, requireBuildTool: true),
        WorldCommandKind.PlaceStructureBatch => command.Payload is (int X, int Y)[] tiles
            ? target.TryPlaceStructureBatch(command.ConnectionId, tiles, command.StructureType, command.Rotation, requireBuildTool: true)
            : new WorldMutationOutcome(OpStatus.Invalid, 0),
        WorldCommandKind.DemolishStructure => target.TryDemolishStructure(command.ConnectionId, command.TileX, command.TileY),
        WorldCommandKind.RepairStructure => target.TryRepairStructure(command.ConnectionId, command.TileX, command.TileY),
        WorldCommandKind.UninstallStructure => target.TryUninstallStructure(command.ConnectionId, command.TileX, command.TileY),
        WorldCommandKind.ToggleDoor => target.TryToggleDoor(command.ConnectionId, command.TileX, command.TileY),
        WorldCommandKind.ToggleNoRoof => target.TryToggleNoRoof(command.ConnectionId, command.TileX, command.TileY, command.Arg0 != 0),
        WorldCommandKind.UpdateBuildPermission => command.Payload is string targetCharacterName
            ? new WorldMutationOutcome(target.TryUpdateBuildPermission(command.ConnectionId, targetCharacterName, command.Arg0 != 0), 0)
            : new WorldMutationOutcome(OpStatus.Invalid, 0),
        WorldCommandKind.SetResting => new(target.TrySetResting(command.ConnectionId, command.Arg0 != 0), 0),
        WorldCommandKind.SelectHotbarSlot => new(target.TrySelectHotbarSlot(command.ConnectionId, (byte)command.Arg0), 0),
        WorldCommandKind.CraftRecipe => new(target.TryCraftRecipe(command.ConnectionId, command.Arg0, command.Arg1), 0),
        WorldCommandKind.MoveInventorySlot => new(target.TryMoveInventorySlot(command.ConnectionId, command.Arg0, command.Arg1, command.Arg3), 0),
        WorldCommandKind.UpgradeInventoryItem => target.TryEnhanceInventoryItem(command.ConnectionId, command.Arg0, command.Arg1),
        WorldCommandKind.DropInventoryItem => new(target.TryDropInventoryItem(command.ConnectionId, command.Arg0, command.Arg2, command.Arg3), 0),
        WorldCommandKind.SplitInventorySlot => new(
            target.TrySplitInventorySlot(command.ConnectionId, command.Arg0, command.Arg1, (ushort)Math.Clamp(command.Arg2, 0, ushort.MaxValue), command.Arg3),
            0),
        WorldCommandKind.SortInventory => new(target.TrySortInventory(command.ConnectionId), 0),
        WorldCommandKind.DestroyInventoryItem => new(target.TryDestroyInventoryItem(command.ConnectionId, command.Arg0, command.Arg2, command.Arg3), 0),
        WorldCommandKind.RepairItem => target.TryRepairItem(command.ConnectionId, command.Arg0, command.Arg1, (byte)command.Arg2, (RepairVenue)command.Arg3),
        WorldCommandKind.EnchantItem => target.TryEnchantItem(
            command.ConnectionId, command.Arg0, command.Arg1, (EnchantAction)(command.Arg2 & 0xFF), command.Arg3, (byte)((command.Arg2 >> 8) & 0xFF)),
        WorldCommandKind.SocketItem => target.TrySocketItem(
            command.ConnectionId, (SocketAction)(command.Arg2 & 0xFF), command.Arg0, (byte)((command.Arg2 >> 8) & 0xFF), command.Arg1),
        WorldCommandKind.AllocateCharacterPoint => new(
            target.TryAllocateCharacterPoint(command.ConnectionId, (PointAllocationKind)command.Arg0, command.Arg1, (ushort)Math.Clamp(command.Arg2, 1, ushort.MaxValue)),
            0),
        WorldCommandKind.SkillTraining => new(
            target.TrySkillTraining(
                command.ConnectionId,
                ((ulong)(uint)command.TileY << 32) | (uint)command.TileX,
                command.Arg0,
                (Carbon.Contracts.Entities.SkillTrainingOp)command.Arg1),
            0),
        WorldCommandKind.EquipSkillSlot => new(
            target.TryEquipSkillSlot(command.ConnectionId, (byte)command.Arg0, command.Arg1),
            0),
        WorldCommandKind.Respawn => new(target.TryRespawn(command.ConnectionId, (Carbon.Contracts.Entities.RespawnMode)command.Arg0), 0),
        WorldCommandKind.CreativeSpawnItem => new(target.TryCreativeSpawnItem(command.ConnectionId, command.Arg0, (ushort)command.Arg2, command.Arg1, (Carbon.Contracts.Items.CreativeInventoryOp)command.Arg3), 0),
        WorldCommandKind.CreativeFlight => new(target.TrySetCreativeFlight(command.ConnectionId, command.Arg0 != 0), 0),
        WorldCommandKind.CharacterRespec => new(target.TryCharacterRespec(command.ConnectionId), 0),

        WorldCommandKind.FarmPlant => this.Farm(command, FarmActionKind.Plant),
        WorldCommandKind.FarmWater => this.Farm(command, FarmActionKind.Water),
        WorldCommandKind.FarmHarvest => this.Farm(command, FarmActionKind.Harvest),
        WorldCommandKind.FarmClear => this.Farm(command, FarmActionKind.Clear),
        WorldCommandKind.PetCommand => new(target.TryPetCommand(command.ConnectionId, (PetAction)command.Arg0, (byte)command.Arg1, (byte)command.Arg2), 0),
        WorldCommandKind.QuestAccept => new(target.TryAcceptQuest(command.ConnectionId), 0),
        WorldCommandKind.QuestTurnIn => new(target.TryTurnInQuest(command.ConnectionId, ((ulong)(uint)command.TileY << 32) | (uint)command.TileX), 0),
        WorldCommandKind.QuestSkip => new(target.TrySkipQuest(command.ConnectionId), 0),
        WorldCommandKind.QuestTrack => new(target.TryTrackQuest(command.ConnectionId, command.Arg0 != 0), 0),
        WorldCommandKind.SeasonExchange => new(
            target.TrySeasonExchange(
                command.ConnectionId,
                ((ulong)(uint)command.TileY << 32) | (uint)command.TileX,
                command.Arg0,
                command.Arg1),
            0),
        WorldCommandKind.SeasonSwitch => new(target.TrySeasonSwitch(command.Arg0), 0),
        WorldCommandKind.TreasureDig => new(target.TryTreasureAction(command.ConnectionId, (TreasureAction)command.Arg0), 0),
        WorldCommandKind.ShrinePray => new(target.TryPray(command.ConnectionId, command.TileX, command.TileY), 0),
        WorldCommandKind.HarvestProp => target.TryHarvestProp(command.ConnectionId, command.TileX, command.TileY),

        // Run by the request class of their feature, or queued on a feature's own queue.
        WorldCommandKind.TraderOpen or WorldCommandKind.TraderSellBatch or WorldCommandKind.TraderBuyBatch or
        WorldCommandKind.FurnaceOpen or WorldCommandKind.FurnaceTransfer or WorldCommandKind.ChestOpen or WorldCommandKind.ChestTransfer or
        WorldCommandKind.PlayerTradeRequest or WorldCommandKind.PlayerTradeRespond or WorldCommandKind.PlayerTradeOffer or
        WorldCommandKind.PlayerTradeCommand or WorldCommandKind.FishingCast or WorldCommandKind.FishingReel or WorldCommandKind.DuelCommand or
        WorldCommandKind.GuildVaultOpen or WorldCommandKind.GuildVaultDeposit or WorldCommandKind.GuildVaultWithdraw or
        WorldCommandKind.GuildVaultDonate or WorldCommandKind.AuctionOpen or WorldCommandKind.AuctionCreate or
        WorldCommandKind.AuctionBuy or WorldCommandKind.AuctionCancel or WorldCommandKind.AuctionClaim or WorldCommandKind.GuildWarCommand or
        WorldCommandKind.MailOpen or
        WorldCommandKind.MailSend or WorldCommandKind.MailClaim or WorldCommandKind.QuickStack or WorldCommandKind.StorageWatch => new WorldMutationOutcome(OpStatus.Invalid, 0),
        _ => new WorldMutationOutcome(OpStatus.Invalid, 0),
    };

    private WorldMutationOutcome Bounty(in WorldCommand command, BountyActionKind action) =>
        new(target.TryBountyAction(command.ConnectionId, action, (byte)command.Arg0, command.TileX, command.TileY, command.Arg2), 0);

    private WorldMutationOutcome Farm(in WorldCommand command, FarmActionKind action) =>
        new(target.TryFarmAction(command.ConnectionId, action, command.TileX, command.TileY), 0);
}
