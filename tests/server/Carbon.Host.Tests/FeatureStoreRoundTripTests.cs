// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Contracts.Social.Guilds;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Carbon.Social.Guilds;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Every column of the mail, auction, guild vault, farm plot, social, guild war and achievement tables is written and read
/// back on every provider, and a commit that fails leaves no changed character behind the cache.
/// </summary>
public sealed class FeatureStoreRoundTripTests
{
    private const long Now = 1_800_000_000_000L;

    private static readonly DateTimeOffset s_time = DateTimeOffset.FromUnixTimeMilliseconds(Now);

    // Every field differs from its default.
    private static readonly ItemSlot s_item = new(
        501U, 7, ulong.MaxValue, 12.5f, 9, 33.25f, new ItemEnchantments(0x0102030405UL, 2), new ItemSockets(0x0401));

    [Theory]
    [OnEachProvider]
    public async Task MailStore_EveryColumn_IsReadBack(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        CharacterRecord recipient = await CharacterAsync(stores, "Bob").ConfigureAwait(true);
        MailRecord mail = new(
            long.MaxValue, Guid.NewGuid(), "Ann", recipient.Id, "Bob", "Chào – 'bạn'", long.MaxValue, [s_item], Now + 5L, IsRead: false);

        await stores.Mail.DeliverAsync(mail, Now).ConfigureAwait(true);

        (await stores.Mail.FindRecipientAsync("bOb").ConfigureAwait(true)).Should().Be(new MailRecipient(recipient.Id, "Bob"));
        MailInbox inbox = await stores.Mail.ListAsync(recipient.Id, 0, MailLimits.PageSize, Now).ConfigureAwait(true);
        inbox.Total.Should().Be(1);
        inbox.Unread.Should().Be(1);
        inbox.Mails.Should().ContainSingle().Which.Should().BeEquivalentTo(mail, o => o.ComparingByMembers<MailRecord>());

        (await stores.Mail.MarkReadAsync(recipient.Id, mail.MailId).ConfigureAwait(true)).Should().BeTrue();
        (await stores.Mail.FindAsync(recipient.Id, mail.MailId, Now).ConfigureAwait(true))!.IsRead.Should().BeTrue();

        // Run out with its contents, it goes back: the two characters change places.
        await stores.Mail.ExpireAsync(Now + 5L, 100L).ConfigureAwait(true);
        (await stores.Mail.FindAsync(mail.SenderId, mail.MailId, Now + 5L).ConfigureAwait(true)).Should().BeEquivalentTo(
            mail with
            {
                SenderId = recipient.Id,
                SenderName = "Bob",
                RecipientId = mail.SenderId,
                RecipientName = "Ann",
                ExpiresAtUnixMs = Now + 105L,
                IsReturned = true,
            },
            o => o.ComparingByMembers<MailRecord>());
    }

    [Theory]
    [OnEachProvider]
    public async Task AuctionStore_EveryColumn_IsReadBack(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        AuctionListingRecord listing = new(long.MaxValue, Guid.NewGuid(), Guid.NewGuid(), "Ann", s_item, 3, 4, 1_000L, Now + 10L);
        Guid buyer = Guid.NewGuid();

        (await stores.Auction.CommitAsync(Commit(AuctionRequestKind.Create, listing, listing.SellerId)).ConfigureAwait(true))
            .Should().Be(AuctionResultCode.Ok);

        (await stores.Auction.FindAsync(listing.ListingId).ConfigureAwait(true))
            .Should().BeEquivalentTo(listing, o => o.ComparingByMembers<AuctionListingRecord>());
        (await stores.Auction.ListBySellerAsync(listing.SellerId).ConfigureAwait(true))
            .Should().ContainSingle().Which.Should().BeEquivalentTo(listing, o => o.ComparingByMembers<AuctionListingRecord>());
        AuctionSearchResult found = await stores.Auction
            .SearchAsync(new AuctionFilter(0, ItemCategory.Tool, 4, AuctionSort.PriceDescending, [(ushort)s_item.ItemId]), Now).ConfigureAwait(true);
        found.Total.Should().Be(1);
        found.Listings.Should().ContainSingle().Which.Should().BeEquivalentTo(listing, o => o.ComparingByMembers<AuctionListingRecord>());

        (await stores.Auction.CommitAsync(Commit(AuctionRequestKind.Cancel, listing, listing.SellerId)).ConfigureAwait(true))
            .Should().Be(AuctionResultCode.Ok);
        AuctionClaimRecord returned = new(listing.ListingId, 0L, s_item);
        (await stores.Auction.FindClaimAsync(listing.SellerId, listing.ListingId).ConfigureAwait(true)).Should().Be(returned);
        (await stores.Auction.ListClaimsAsync(listing.SellerId, 5).ConfigureAwait(true)).Should().Equal(returned);

        AuctionListingRecord sold = listing with { ListingId = 1L };
        _ = await stores.Auction.CommitAsync(Commit(AuctionRequestKind.Create, sold, sold.SellerId)).ConfigureAwait(true);
        (await stores.Auction.CommitAsync(Commit(AuctionRequestKind.Buy, sold, buyer)).ConfigureAwait(true)).Should().Be(AuctionResultCode.Ok);
        (await stores.Auction.FindClaimAsync(sold.SellerId, sold.ListingId).ConfigureAwait(true))
            .Should().Be(new AuctionClaimRecord(sold.ListingId, 900L, default));

        static AuctionCommit Commit(AuctionRequestKind kind, AuctionListingRecord listing, Guid actor) =>
            new(Guid.NewGuid(), kind, null, listing, actor, Guid.NewGuid(), 900L, 5, Now);
    }

    [Theory]
    [OnEachProvider]
    public async Task GuildVaultStore_EveryColumn_IsReadBack(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        CharacterRecord actor = await CharacterAsync(stores, "Ann").ConfigureAwait(true);
        Guid guild = await GuildAsync(stores, "Vault", "VT", actor.Id).ConfigureAwait(true);
        GuildVaultLogEntry entry = new(actor.Id, "Ann", GuildVaultLogKind.Withdraw, ushort.MaxValue, long.MaxValue, Now);
        GuildVaultCommit commit = new(
            Guid.NewGuid(), guild, actor with { Gold = 3L }, [new GuildVaultSlotRecord(byte.MaxValue, s_item)], 5, long.MaxValue, entry, Now);

        await stores.GuildVault.CommitAsync(commit).ConfigureAwait(true);

        GuildVaultRecord vault = await stores.GuildVault.LoadAsync(guild).ConfigureAwait(true);
        vault.Level.Should().Be(5);
        vault.Donated.Should().Be(long.MaxValue);
        vault.Slots.Should().Equal(new GuildVaultSlotRecord(byte.MaxValue, s_item));
        (await stores.GuildVault.LoadLogAsync(guild, 10).ConfigureAwait(true)).Should().Equal(entry);
        (await stores.GuildVault.CountWithdrawalsAsync(guild, actor.Id, Now).ConfigureAwait(true)).Should().Be(1);
        (await stores.GuildVault.HasItemsAsync(guild).ConfigureAwait(true)).Should().BeTrue();
        (await stores.GuildVault.IsCommittedAsync(commit.OperationId).ConfigureAwait(true)).Should().BeTrue();
    }

    [Theory]
    [OnEachProvider]
    public async Task FarmPlotStore_EveryColumn_IsReadBack(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        FarmPlotRecord plot = new("skyhaven", int.MinValue, int.MaxValue, ulong.MaxValue, byte.MaxValue, 1L, 2L, 3L, long.MaxValue);
        FarmPlotRecord other = plot with { TileX = 1, TileY = 2 };
        ChunkDeltaRecord chunk = new(int.MinValue, int.MaxValue, uint.MaxValue, ushort.MaxValue, [9, 0, 9], "skyhaven");

        await stores.WorldRows.CommitAsync(new WorldRowsCommit("skyhaven", [plot with { Crop = 1 }, other], [], [], [], [])).ConfigureAwait(true);
        await stores.WorldRows.CommitAsync(new WorldRowsCommit("skyhaven", [plot], [(other.TileX, other.TileY)], [chunk], [], [])).ConfigureAwait(true);

        (await stores.FarmPlots.LoadAsync("skyhaven").ConfigureAwait(true)).Should().Equal(plot);
        (await stores.ChunkDeltas.LoadAllAsync().ConfigureAwait(true))
            .Should().BeEquivalentTo([chunk], o => o.ComparingByMembers<ChunkDeltaRecord>());
    }

    [Theory]
    [OnEachProvider]
    public async Task SocialStore_EveryColumn_IsReadBack(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        CharacterRecord ann = await CharacterAsync(stores, "Ann").ConfigureAwait(true);
        CharacterRecord bob = await CharacterAsync(stores, "Bob").ConfigureAwait(true);
        await stores.Characters.SaveBatchAsync(
            [ann with { Power = 900UL, Class = HeroArchetypeClass.Ranger, LastOnlineUtcMs = Now }]).ConfigureAwait(true);
        GuildMember member = new(ann.Id, "Ann", GuildRank.Officer, JoinedUnixSeconds: 77L);
        GuildRecord guild = new(Guid.NewGuid(), "Rồng", "RG", s_time, [member], "Boss", 0);
        GuildApplicationRecord application = new(guild.GuildId, ann.Id, "Ann", s_time);

        await stores.Social.Friends.AddFriendshipAsync(new FriendRecord(ann.Id, "Ann"), new FriendRecord(bob.Id, "Bob")).ConfigureAwait(true);
        await stores.Social.Guilds.SaveGuildAsync(guild).ConfigureAwait(true);
        await stores.Social.Applications.UpsertGuildApplicationAsync(application).ConfigureAwait(true);

        (await stores.Social.Friends.LoadFriendsAsync(bob.Id).ConfigureAwait(true))
            .Should().Equal(new FriendRecord(ann.Id, "Ann", 900UL, (byte)HeroArchetypeClass.Ranger, Now / 1000L));
        GuildRecord loaded = (await stores.Social.Guilds.LoadGuildsAsync().ConfigureAwait(true)).Should().ContainSingle().Subject;
        loaded.Should().BeEquivalentTo(guild, o => o.ComparingByMembers<GuildRecord>().Excluding(g => g.Members));
        loaded.Members.Should().Equal(member with { Power = 900UL, ClassId = (byte)HeroArchetypeClass.Ranger, LastOnlineUnixSeconds = Now / 1000L });
        (await stores.Social.Applications.LoadGuildApplicationsAsync().ConfigureAwait(true))
            .Should().Equal(application with { Power = 900UL, ClassId = (byte)HeroArchetypeClass.Ranger });
    }

    [Theory]
    [OnEachProvider]
    public async Task GuildWarStore_EveryColumn_IsReadBack(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        Guid first = await GuildAsync(stores, "First", "F1", Guid.NewGuid()).ConfigureAwait(true);
        Guid second = await GuildAsync(stores, "Second", "S2", Guid.NewGuid()).ConfigureAwait(true);
        GuildWarResultRecord result = new(Guid.NewGuid(), first, second, Now, 3, 2, 25, 10);

        await stores.GuildWar.SaveResultAsync(result).ConfigureAwait(true);

        (await stores.GuildWar.LoadResultsSinceAsync(Now).ConfigureAwait(true)).Should().Equal(result);
        (await stores.GuildWar.LoadResultsSinceAsync(Now + 1L).ConfigureAwait(true)).Should().BeEmpty();
        (await stores.Social.Guilds.LoadGuildsAsync().ConfigureAwait(true))
            .Should().Contain(g => g.GuildId == first && g.Renown == 25).And.Contain(g => g.GuildId == second && g.Renown == 10);
    }

    [Theory]
    [OnEachProvider]
    public async Task AchievementStore_EveryColumn_IsReadBack(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        CharacterAchievementRecord latest = new(Guid.NewGuid(), "kills:5", "first_blood", "slayer");

        await stores.Achievements.UpsertAsync(latest with { Counters = "kills:1", Earned = "", TitleId = "" }).ConfigureAwait(true);
        await stores.Achievements.UpsertAsync(latest).ConfigureAwait(true);

        (await stores.Achievements.LoadAsync(latest.CharacterId).ConfigureAwait(true)).Should().Be(latest);
        (await stores.Achievements.LoadAsync(Guid.NewGuid()).ConfigureAwait(true)).Should().BeNull();
    }

    [Theory]
    [OnEachProvider("mail", "characters", "UPDATE")]
    [OnEachProvider("auction", "characters", "UPDATE")]
    [OnEachProvider("vault", "guild_vault_log", "INSERT")]
    [OnEachProvider("farm", "characters", "UPDATE")]
    public async Task Commit_FailingHalfWay_LeavesNoChangedCharacterInTheCache(
        DatabaseProvider provider, string feature, string table, string operation)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        CharacterRecord character = await CharacterAsync(stores, "Ann").ConfigureAwait(true);
        Guid guild = await GuildAsync(stores, "Vault", "VT", character.Id).ConfigureAwait(true);
        _ = await stores.Characters.FindByIdAsync(character.Id).ConfigureAwait(true);

        // Behind the cache's back, so an entry that was not dropped still answers the old gold.
        await database.ExecuteAsync("UPDATE characters SET gold = 11;").ConfigureAwait(true);
        await database.BreakAsync(table, operation).ConfigureAwait(true);

        await FluentActions.Awaiting(() => CommitAsync(stores, feature, character with { Gold = 999L }, guild))
            .Should().ThrowAsync<Exception>();

        (await stores.Characters.FindByIdAsync(character.Id).ConfigureAwait(true))!.Gold.Should().Be(11L);
    }

    [Theory]
    [OnEachProvider("mail")]
    [OnEachProvider("auction")]
    [OnEachProvider("vault")]
    [OnEachProvider("farm")]
    public async Task Commit_Succeeding_AnswersTheNewCharacter(DatabaseProvider provider, string feature)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        CharacterRecord character = await CharacterAsync(stores, "Ann").ConfigureAwait(true);
        Guid guild = await GuildAsync(stores, "Vault", "VT", character.Id).ConfigureAwait(true);
        _ = await stores.Characters.FindByIdAsync(character.Id).ConfigureAwait(true);

        await CommitAsync(stores, feature, character with { Gold = 999L }, guild).ConfigureAwait(true);

        (await stores.Characters.FindByIdAsync(character.Id).ConfigureAwait(true))!.Gold.Should().Be(999L);
        using PersistenceStores restarted = database.Open();
        (await restarted.Characters.FindByIdAsync(character.Id).ConfigureAwait(true))!.Gold.Should().Be(999L);
    }

    [Theory]
    [OnEachProvider("mail", false)]
    [OnEachProvider("auction", false)]
    [OnEachProvider("vault", false)]
    [OnEachProvider("farm", true)]
    public async Task Commit_OfACharacterWithoutARow_FailsUnlessItIsAFarmSave(DatabaseProvider provider, string feature, bool commits)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
        CharacterRecord character = await CharacterAsync(stores, "Ann").ConfigureAwait(true);
        Guid guild = await GuildAsync(stores, "Vault", "VT", character.Id).ConfigureAwait(true);

        Func<Task> commit = () => CommitAsync(stores, feature, character with { Id = Guid.NewGuid() }, guild);

        if (commits)
        {
            await commit.Should().NotThrowAsync();
        }
        else
        {
            await commit.Should().ThrowAsync<InvalidOperationException>();
        }
    }

    private static async Task CommitAsync(PersistenceStores stores, string feature, CharacterRecord character, Guid guild)
    {
        switch (feature)
        {
            case "mail":
                MailRecord mail = new(1L, character.Id, "Ann", Guid.NewGuid(), "Bob", "", 1L, [], Now + 10L);
                (await stores.Mail.SendAsync(new MailSendCommit(Guid.NewGuid(), character, mail, 5, 5, Now))
                    .ConfigureAwait(true)).Should().Be(MailResultCode.Ok);
                break;

            case "auction":
                AuctionListingRecord listing = new(1L, character.Id, character.AccountId, "Ann", s_item, 0, 0, 10L, Now + 10L);
                (await stores.Auction.CommitAsync(new AuctionCommit(
                    Guid.NewGuid(), AuctionRequestKind.Create, character, listing, character.Id, character.AccountId, 0L, 5, Now))
                    .ConfigureAwait(true)).Should().Be(AuctionResultCode.Ok);
                break;

            case "vault":
                await stores.GuildVault.CommitAsync(new GuildVaultCommit(
                    Guid.NewGuid(), guild, character, [], 1, 0L,
                    new GuildVaultLogEntry(character.Id, "Ann", GuildVaultLogKind.Donate, 0, 1L, Now), Now)).ConfigureAwait(true);
                break;

            default:
                await stores.WorldRows.CommitAsync(new WorldRowsCommit("overworld", [], [], [], [character], [])).ConfigureAwait(true);
                break;
        }
    }

    private static async Task<Guid> GuildAsync(PersistenceStores stores, string name, string tag, Guid leader)
    {
        Guid id = Guid.NewGuid();
        await stores.Social.Guilds.SaveGuildAsync(new GuildRecord(id, name, tag, s_time, [new GuildMember(leader, name, GuildRank.Leader)]))
            .ConfigureAwait(true);
        return id;
    }

    private static async Task<CharacterRecord> CharacterAsync(PersistenceStores stores, string name)
    {
        AccountRecord account = new(
            Guid.NewGuid(), name, name.ToUpperInvariant(), new PasswordVerifier(string.Empty), s_time, IsBanned: false);
        (await stores.Accounts.TryCreateAsync(account).ConfigureAwait(true)).Should().BeTrue();
        CharacterRecord character = new(Guid.NewGuid(), account.Id, name, 100UL, TestLooks.Human, 0f, 0f, 1f, 1f, 0, [], s_time);
        (await stores.Characters.TryCreateAsync(character).ConfigureAwait(true)).Should().BeTrue();
        return character;
    }
}
