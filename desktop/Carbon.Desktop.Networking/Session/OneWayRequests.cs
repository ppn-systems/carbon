// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Frozen;
using Carbon.Contracts.Entities.C2S;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Maps.C2S;
using Carbon.Contracts.Social.C2S;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// The requests the client sends without waiting for a reply. Movement and attacks are left out (they are input, not an
/// action to answer), and so is every request that awaits its reply and reports a refusal itself.
/// </summary>
internal static class OneWayRequests
{
    private static readonly FrozenSet<ushort> s_opCodes = FrozenSet.ToFrozenSet(
    [
        AchievementCommand.StaticOpCode,
        PartyCommand.StaticOpCode,
        FriendCommand.StaticOpCode,
        GuildCommand.StaticOpCode,
        GuildDirectoryRequest.StaticOpCode,
        GuildVaultCommand.StaticOpCode,
        GuildWarCommand.StaticOpCode,
        ChatSend.StaticOpCode,
        ChatBlockRequest.StaticOpCode,
        CommandExecute.StaticOpCode,
        SystemNoticeAnswer.StaticOpCode,
        DuelCommand.StaticOpCode,
        PetCommand.StaticOpCode,
        CreativeFlightRequest.StaticOpCode,
        EntityAllocatePoint.StaticOpCode,
        CharacterRespecRequest.StaticOpCode,
        EntityEquipSkill.StaticOpCode,
        EntityRestRequest.StaticOpCode,
        EntityPickupLoot.StaticOpCode,
        AuctionCreate.StaticOpCode,
        AuctionQuery.StaticOpCode,
        AuctionCommand.StaticOpCode,
        BountyBoardAction.StaticOpCode,
        RiftCommand.StaticOpCode,
        TowerCommand.StaticOpCode,
        TraderOpenRequest.StaticOpCode,
        MailSend.StaticOpCode,
        MailQuery.StaticOpCode,
        MailCommand.StaticOpCode,
        ChestOpenRequest.StaticOpCode,
        ChestTransferRequest.StaticOpCode,
        QuickStackRequest.StaticOpCode,
        StorageWatchRequest.StaticOpCode,
        FurnaceOpenRequest.StaticOpCode,
        FurnaceTransferRequest.StaticOpCode,
        PlayerTradeRequest.StaticOpCode,
        PlayerTradeRespond.StaticOpCode,
        PlayerTradeOffer.StaticOpCode,
        PlayerTradeCommand.StaticOpCode,
        MoveInventorySlot.StaticOpCode,
        DropInventoryItem.StaticOpCode,
        SplitInventorySlot.StaticOpCode,
        SortInventory.StaticOpCode,
        DestroyInventoryItem.StaticOpCode,
        CreativeSpawnItem.StaticOpCode,
        CraftItem.StaticOpCode,
        SelectHotbarSlot.StaticOpCode,
        MapStructureDemolish.StaticOpCode,
        MapPropHarvest.StaticOpCode,
        MapStructurePlace.StaticOpCode,
        MapStructurePlaceBatch.StaticOpCode,
        PortalInteract.StaticOpCode,
        MapDoorToggle.StaticOpCode,
        MapStructureRepair.StaticOpCode,
        MapStructureUninstall.StaticOpCode,
        MapRoofToggle.StaticOpCode,
    ]);

    /// <summary>Gets whether <paramref name="opCode"/> is sent without a waiter.</summary>
    public static bool Includes(ushort opCode) => s_opCodes.Contains(opCode);
}
