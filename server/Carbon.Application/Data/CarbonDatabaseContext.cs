// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.Data.Tables.Core;
using Carbon.Application.Data.Tables.Economy;
using Carbon.Application.Data.Tables.Identity;
using Carbon.Application.Data.Tables.Progression;
using Carbon.Application.Data.Tables.Social;
using Carbon.Application.Data.Tables.World;
using Nalix.Database;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data;

[DatabaseContext]
internal sealed partial class CarbonDatabaseContext : DatabaseContext
{
    public DatabaseTable<int, SchemaVersion> SchemaVersions => this.Set<int, SchemaVersion>();
    public DatabaseTable<Guid, Account> Accounts => this.Set<Guid, Account>();
    public DatabaseTable<Guid, Character> Characters => this.Set<Guid, Character>();
    public DatabaseTable<ulong, RememberToken> RememberTokens => this.Set<ulong, RememberToken>();
    public DatabaseTable<ulong, ChunkDelta> ChunkDeltas => this.Set<ulong, ChunkDelta>();
    public DatabaseTable<ulong, FarmPlot> FarmPlots => this.Set<ulong, FarmPlot>();
    public DatabaseTable<long, TraderStock> TraderStocks => this.Set<long, TraderStock>();
    public DatabaseTable<int, GameplaySecret> GameplaySecrets => this.Set<int, GameplaySecret>();
    public DatabaseTable<string, WorldSettings> WorldSettings => this.Set<string, WorldSettings>();
    public DatabaseTable<string, WorldClock> WorldClocks => this.Set<string, WorldClock>();
    public DatabaseTable<ulong, BuildPermission> BuildPermissions => this.Set<ulong, BuildPermission>();
    public DatabaseTable<Guid, ChatModeration> ChatModeration => this.Set<Guid, ChatModeration>();
    public DatabaseTable<ulong, Friend> Friends => this.Set<ulong, Friend>();
    public DatabaseTable<Guid, Guild> Guilds => this.Set<Guid, Guild>();
    public DatabaseTable<Guid, GuildMember> GuildMembers => this.Set<Guid, GuildMember>();
    public DatabaseTable<ulong, GuildApplication> GuildApplications => this.Set<ulong, GuildApplication>();
    public DatabaseTable<ulong, GuildVaultSlot> GuildVaultSlots => this.Set<ulong, GuildVaultSlot>();
    public DatabaseTable<ulong, GuildVaultLog> GuildVaultLogs => this.Set<ulong, GuildVaultLog>();
    public DatabaseTable<Guid, GuildWarResult> GuildWarResults => this.Set<Guid, GuildWarResult>();
    public DatabaseTable<long, AuctionListing> AuctionListings => this.Set<long, AuctionListing>();
    public DatabaseTable<long, AuctionClaim> AuctionClaims => this.Set<long, AuctionClaim>();
    public DatabaseTable<Guid, BountyBoard> BountyBoards => this.Set<Guid, BountyBoard>();
    public DatabaseTable<Guid, CharacterCodex> Codex => this.Set<Guid, CharacterCodex>();
    public DatabaseTable<Guid, TreasureHunt> TreasureHunts => this.Set<Guid, TreasureHunt>();
    public DatabaseTable<Guid, TowerProgress> TowerProgress => this.Set<Guid, TowerProgress>();
    public DatabaseTable<Guid, RiftProgress> RiftProgress => this.Set<Guid, RiftProgress>();
    public DatabaseTable<Guid, CharacterAchievement> Achievements => this.Set<Guid, CharacterAchievement>();
    public DatabaseTable<long, MailMessage> Mails => this.Set<long, MailMessage>();
    public DatabaseTable<Guid, MailSendDay> MailSendDays => this.Set<Guid, MailSendDay>();
}
