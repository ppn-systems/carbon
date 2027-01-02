// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Frozen;
using Carbon.Contracts.Adventures.Achievements.C2S;
using Carbon.Contracts.Adventures.Bounties.C2S;
using Carbon.Contracts.Adventures.Rifts.C2S;
using Carbon.Contracts.Adventures.Towers.C2S;
using Carbon.Contracts.Entities.Duels.C2S;
using Carbon.Contracts.Entities.Growth.C2S;
using Carbon.Contracts.Entities.Movement.C2S;
using Carbon.Contracts.Entities.Pets.C2S;
using Carbon.Contracts.Entities.Presence.C2S;
using Carbon.Contracts.Entities.Skills.C2S;
using Carbon.Contracts.Entities.Vitals.C2S;
using Carbon.Contracts.Items.Auctions.C2S;
using Carbon.Contracts.Items.Crafting.C2S;
using Carbon.Contracts.Items.Creative.C2S;
using Carbon.Contracts.Items.Exchange.C2S;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Contracts.Items.Mail.C2S;
using Carbon.Contracts.Items.Smelting.C2S;
using Carbon.Contracts.Items.Storage.C2S;
using Carbon.Contracts.Items.Traders.C2S;
using Carbon.Contracts.Maps.Building.C2S;
using Carbon.Contracts.Maps.Days.C2S;
using Carbon.Contracts.Maps.Doors.C2S;
using Carbon.Contracts.Maps.Harvesting.C2S;
using Carbon.Contracts.Maps.Shrines.C2S;
using Carbon.Contracts.Maps.Travel.C2S;
using Carbon.Contracts.Social.Chat.C2S;
using Carbon.Contracts.Social.Commands.C2S;
using Carbon.Contracts.Social.Friends.C2S;
using Carbon.Contracts.Social.Guilds.C2S;
using Carbon.Contracts.Social.GuildVault.C2S;
using Carbon.Contracts.Social.GuildWars.C2S;
using Carbon.Contracts.Social.Notices.C2S;
using Carbon.Contracts.Social.Parties.C2S;

namespace Carbon.App.Networking.Session;

/// <summary>
/// The requests the client sends without waiting for a reply. Movement and attacks are left out (they are input, not an
/// action to answer), and so is every request that awaits its reply and reports a refusal itself.
/// </summary>
internal static class OneWayRequests
{
    private static readonly FrozenSet<ushort> s_opCodes = FrozenSet.ToFrozenSet(
    [
        ListAchievements.StaticOpCode,
        SleepUntilDawn.StaticOpCode,
        SelectTitle.StaticOpCode,
        InviteToParty.StaticOpCode,
        LeaveParty.StaticOpCode,
        KickPartyMember.StaticOpCode,
        PromotePartyMember.StaticOpCode,
        DisbandParty.StaticOpCode,
        RequestFriend.StaticOpCode,
        RemoveFriend.StaticOpCode,
        FoundGuild.StaticOpCode,
        InviteToGuild.StaticOpCode,
        LeaveGuild.StaticOpCode,
        KickGuildMember.StaticOpCode,
        PromoteGuildMember.StaticOpCode,
        DemoteGuildMember.StaticOpCode,
        HandOverGuildLead.StaticOpCode,
        DisbandGuild.StaticOpCode,
        SetGuildNotice.StaticOpCode,
        ApplyToGuild.StaticOpCode,
        CancelGuildApplication.StaticOpCode,
        AcceptGuildApplication.StaticOpCode,
        DeclineGuildApplication.StaticOpCode,
        ListGuilds.StaticOpCode,
        OpenGuildVault.StaticOpCode,
        DepositInGuildVault.StaticOpCode,
        WithdrawFromGuildVault.StaticOpCode,
        DonateToGuild.StaticOpCode,
        ChallengeGuild.StaticOpCode,
        AcceptGuildWar.StaticOpCode,
        DeclineGuildWar.StaticOpCode,
        SignUpForGuildWar.StaticOpCode,
        LeaveGuildWar.StaticOpCode,
        SendChatLine.StaticOpCode,
        SetPlayerBlocked.StaticOpCode,
        RunCommandLine.StaticOpCode,
        AnswerSystemNotice.StaticOpCode,
        InviteToDuel.StaticOpCode,
        AcceptDuel.StaticOpCode,
        DeclineDuel.StaticOpCode,
        ForfeitDuel.StaticOpCode,
        SummonPet.StaticOpCode,
        DismissPet.StaticOpCode,
        FeedPet.StaticOpCode,
        ReleasePet.StaticOpCode,
        SetCreativeFlight.StaticOpCode,
        AllocatePoint.StaticOpCode,
        ResetAttributes.StaticOpCode,
        EquipSkill.StaticOpCode,
        SetResting.StaticOpCode,
        PickUpLoot.StaticOpCode,
        CreateAuction.StaticOpCode,
        ListAuctions.StaticOpCode,
        BuyAuction.StaticOpCode,
        CancelAuction.StaticOpCode,
        ClaimAuction.StaticOpCode,
        ListBounties.StaticOpCode,
        AcceptBounty.StaticOpCode,
        ClaimBounty.StaticOpCode,
        AbandonBounty.StaticOpCode,
        ViewRift.StaticOpCode,
        OpenRift.StaticOpCode,
        AnswerRift.StaticOpCode,
        LeaveRift.StaticOpCode,
        ViewTower.StaticOpCode,
        EnterTower.StaticOpCode,
        StartNextTowerFloor.StaticOpCode,
        LeaveTower.StaticOpCode,
        ClaimTowerReward.StaticOpCode,
        OpenTrader.StaticOpCode,
        SendMail.StaticOpCode,
        ListMail.StaticOpCode,
        ClaimMail.StaticOpCode,
        DeleteMail.StaticOpCode,
        MarkMailRead.StaticOpCode,
        OpenChest.StaticOpCode,
        TransferChestItem.StaticOpCode,
        QuickStackItems.StaticOpCode,
        WatchStorage.StaticOpCode,
        OpenFurnace.StaticOpCode,
        TransferFurnaceItem.StaticOpCode,
        RequestPlayerTrade.StaticOpCode,
        AnswerPlayerTrade.StaticOpCode,
        SetPlayerTradeOffer.StaticOpCode,
        LockPlayerTrade.StaticOpCode,
        UnlockPlayerTrade.StaticOpCode,
        ConfirmPlayerTrade.StaticOpCode,
        CancelPlayerTrade.StaticOpCode,
        MoveInventorySlot.StaticOpCode,
        DropInventoryItem.StaticOpCode,
        SplitInventorySlot.StaticOpCode,
        SortInventory.StaticOpCode,
        DestroyInventoryItem.StaticOpCode,
        AddCreativeItem.StaticOpCode,
        SetCreativeSlot.StaticOpCode,
        ClearCreativeBackpack.StaticOpCode,
        CraftItem.StaticOpCode,
        SelectHotbarSlot.StaticOpCode,
        DemolishStructure.StaticOpCode,
        HarvestProp.StaticOpCode,
        PlaceStructure.StaticOpCode,
        PlaceStructureBatch.StaticOpCode,
        UsePortal.StaticOpCode,
        PrayAtShrine.StaticOpCode,
        ListWaystones.StaticOpCode,
        RenameWaystone.StaticOpCode,
        ToggleDoor.StaticOpCode,
        RepairStructure.StaticOpCode,
        UninstallStructure.StaticOpCode,
        SetNoRoofZone.StaticOpCode,
    ]);

    /// <summary>Gets whether <paramref name="opCode"/> is sent without a waiter.</summary>
    public static bool Includes(ushort opCode) => s_opCodes.Contains(opCode);
}
