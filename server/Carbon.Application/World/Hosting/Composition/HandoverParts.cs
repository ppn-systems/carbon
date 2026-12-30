// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Social.Vault;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Persistence.Characters;
using Carbon.Application.World.Persistence.Handover;
using Carbon.Application.World.Players;
using Carbon.Application.World.Storage;
using Carbon.Economy.Vault;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>The handovers of a world (ADR-182): the parts they share, and one way through the tick for each feature.</summary>
internal sealed class HandoverParts
{
    public HandoverParts(WorldBlueprint built, Func<Guid, Task> saveHarvest)
    {
        void MarkInventoryDirty(PlayerState s) => built.Character.Changes.MarkDirty(s, inventoryChanged: true);
        this.GoldRoom = new(built.Ground.Players);
        this.Admission = new(
            built.Character.BagLocks.IsBagLocked, built.Character.SaveQueue, built.Character.Exchanges, built.Character.LateSaves);
        this.Hold = new(
            built.Character.SaveHolds, built.Ground.CharacterWrites, saveHarvest, built.Character.Records, built.Ground.Tables);
        this.Delivery = new(
            built.Ground.Players, built.Ground.Simulation, built.Character.SaveQueue, built.Ground.BagReplicator,
            new BagSpill(built.Creature.GroundLoot, built.Ground.Tables), MarkInventoryDirty, built.Ground.Clock);
        BagNews news = new(built.Ground.BagReplicator, MarkInventoryDirty);

        this.Auction = new(
            new Auction.AuctionHandovers(
                built.Ground.LivingPlayers, built.Ground.NpcReach.IsNearAuctioneer, built.Character.Needs, built.Ground.Tables),
            this.Admission, this.Hold, this.GoldRoom, this.Delivery, news, built.Ground.Clock);
        this.Mail = new(
            new Mail.MailHandovers(built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld, built.Character.Needs),
            this.Admission, this.Hold, this.GoldRoom, this.Delivery, news, built.Ground.Clock);
        GuildVaultHandovers vault = new(
            built.Dependencies.WorldId, built.Ground.LivingPlayers, built.Ground.ChunkWorld, built.Ground.Tables)
        {
            Opened = connectionId => built.Hand.CommandActs.TellOpening(
                WorldCommandKind.GuildVaultOpen, connectionId, GuildVaultSite.Tile.X, GuildVaultSite.Tile.Y),
        };
        this.GuildVault = new(vault, this.Admission, this.Hold, this.GoldRoom, this.Delivery, news, built.Ground.Clock);
    }

    internal KeptGoldRoom GoldRoom { get; }

    internal HoldAdmission Admission { get; }

    internal CharacterHold Hold { get; }

    internal GoodsDelivery Delivery { get; }

    internal HandoverSteps<AuctionTicket> Auction { get; }

    internal HandoverSteps<MailTicket> Mail { get; }

    internal HandoverSteps<GuildVaultTicket> GuildVault { get; }
}
