// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Entities;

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
        WorldCommandKind.AllocateCharacterPoint,
        WorldCommandKind.SkillTraining,
        WorldCommandKind.EquipSkillSlot,
        WorldCommandKind.Respawn,
        WorldCommandKind.CharacterRespec,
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
        WorldCommandKind.CharacterRespec => new(target.TryCharacterRespec(command.ConnectionId), 0),


        // Run by the request class of their feature, or queued on a feature's own queue.
        WorldCommandKind.SelectHotbarSlot or WorldCommandKind.CraftRecipe or WorldCommandKind.MoveInventorySlot or WorldCommandKind.SplitInventorySlot or
        WorldCommandKind.SortInventory or WorldCommandKind.DestroyInventoryItem or WorldCommandKind.DropInventoryItem or WorldCommandKind.UpgradeInventoryItem or
        WorldCommandKind.RepairItem or WorldCommandKind.EnchantItem or WorldCommandKind.SocketItem or WorldCommandKind.CreativeSpawnItem or
        WorldCommandKind.CreativeFlight or
        WorldCommandKind.HarvestProp or
        WorldCommandKind.ShrinePray or
        WorldCommandKind.FarmPlant or WorldCommandKind.FarmWater or WorldCommandKind.FarmHarvest or WorldCommandKind.FarmClear or
        WorldCommandKind.PetCommand or
        WorldCommandKind.SeasonExchange or WorldCommandKind.SeasonSwitch or
        WorldCommandKind.QuestAccept or WorldCommandKind.QuestTurnIn or WorldCommandKind.QuestTrack or WorldCommandKind.QuestSkip or
        WorldCommandKind.TreasureDig or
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

}
