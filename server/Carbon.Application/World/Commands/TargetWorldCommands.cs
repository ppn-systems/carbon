// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;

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


        // Run by the request class of their feature, or queued on a feature's own queue.
        WorldCommandKind.AllocateCharacterPoint or WorldCommandKind.SkillTraining or WorldCommandKind.EquipSkillSlot or WorldCommandKind.CharacterRespec or WorldCommandKind.SetResting or WorldCommandKind.Respawn or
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
