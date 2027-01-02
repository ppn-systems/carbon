// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Achievements.C2S;
using Carbon.Contracts.Adventures.Bounties.C2S;
using Carbon.Contracts.Adventures.Bounties.S2C;
using Carbon.Contracts.Adventures.Quests.C2S;
using Carbon.Contracts.Adventures.Rifts.C2S;
using Carbon.Contracts.Adventures.Rifts.S2C;
using Carbon.Contracts.Adventures.Towers.C2S;
using Carbon.Contracts.Adventures.Towers.S2C;
using Carbon.Contracts.Adventures.Treasure.C2S;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Growth.C2S;
using Carbon.Contracts.Items.Auctions.C2S;
using Carbon.Contracts.Items.Auctions.S2C;
using Carbon.Contracts.Items.Creative.C2S;
using Carbon.Contracts.Items.Exchange.C2S;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Contracts.Items.Forge.S2C;
using Carbon.Contracts.Items.Mail.C2S;
using Carbon.Contracts.Items.Mail.S2C;
using Carbon.Contracts.Maps.Farming.C2S;
using Carbon.Contracts.Maps.Travel.C2S;
using Carbon.Contracts.Maps.Travel.S2C;
using FluentAssertions;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.Codec.ProtocolFrames;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>
/// One packet per verb (ADR-191 D8): each reaches its own handler on a running server and is answered, and the verbs of
/// one feature spend one budget.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class VerbLiveTests
{
    [Fact]
    public async Task EveryVerb_ReachesItsHandlerAndIsAnswered_AndAFeatureHasOneBudget()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            LiveHeroClient hero = await live.JoinAsync("ann", new HeroSeed { Tile = live.SpawnTile(LiveWorld.Skyhaven) }).ConfigureAwait(true);
            TcpSession tcp = hero.Client.Connection.Tcp!;
            Verbs verbs = new(live, tcp);

            // The live server stands a double in for the achievement ledger, whose answers its own tests cover.
            await verbs.ReachedAsync<ListAchievements>().ConfigureAwait(true);
            // Apart from the other gem verbs: six in a row are more than the burst of their one budget.
            await verbs.MutatedAsync<CombineAllGems>().ConfigureAwait(true);
            await verbs.ReachedAsync<SelectTitle>(p => p.TitleId = string.Empty).ConfigureAwait(true);
            await verbs.AnsweredAsync<ListBounties, BountyBoardReply>().ConfigureAwait(true);
            await verbs.AnsweredAsync<AcceptBounty, BountyBoardReply>().ConfigureAwait(true);
            await verbs.AnsweredAsync<ClaimBounty, BountyBoardReply>().ConfigureAwait(true);
            await verbs.AnsweredAsync<AbandonBounty, BountyBoardReply>().ConfigureAwait(true);
            await verbs.MutatedAsync<AcceptQuest>().ConfigureAwait(true);
            await verbs.MutatedAsync<TurnInQuest>().ConfigureAwait(true);
            await verbs.MutatedAsync<TrackQuest>().ConfigureAwait(true);
            await verbs.MutatedAsync<SkipQuest>().ConfigureAwait(true);
            await verbs.MutatedAsync<DigTreasure>().ConfigureAwait(true);
            await verbs.MutatedAsync<AbandonTreasureHunt>().ConfigureAwait(true);
            await verbs.AnsweredAsync<ViewRift, RiftChangedEvent>().ConfigureAwait(true);
            await verbs.AnsweredAsync<OpenRift, RiftChangedEvent>().ConfigureAwait(true);
            await verbs.AnsweredAsync<AnswerRift, RiftChangedEvent>().ConfigureAwait(true);
            await verbs.AnsweredAsync<LeaveRift, RiftChangedEvent>().ConfigureAwait(true);
            await verbs.AnsweredAsync<ViewTower, TowerChangedEvent>().ConfigureAwait(true);
            await verbs.AnsweredAsync<EnterTower, TowerChangedEvent>().ConfigureAwait(true);
            await verbs.AnsweredAsync<LeaveTower, TowerChangedEvent>().ConfigureAwait(true);
            await verbs.AnsweredAsync<StartNextTowerFloor, TowerChangedEvent>().ConfigureAwait(true);
            await verbs.AnsweredAsync<ClaimTowerReward, TowerChangedEvent>().ConfigureAwait(true);
            await verbs.MutatedAsync<StartSkillTraining>().ConfigureAwait(true);
            await verbs.MutatedAsync<SkipSkillTraining>().ConfigureAwait(true);
            await verbs.MutatedAsync<CancelSkillTraining>().ConfigureAwait(true);
            await verbs.MutatedAsync<PlantCrop>().ConfigureAwait(true);
            await verbs.MutatedAsync<WaterPlot>().ConfigureAwait(true);
            await verbs.MutatedAsync<HarvestPlot>().ConfigureAwait(true);
            await verbs.MutatedAsync<ClearPlot>().ConfigureAwait(true);
            await verbs.AnsweredAsync<ListWaystones, ListWaystonesReply>().ConfigureAwait(true);
            await verbs.AnsweredAsync<RenameWaystone, ListWaystonesReply>(p => p.Name = "home").ConfigureAwait(true);
            // A press on no trade changes nothing and says nothing (TradeLiveTests has the answers to real presses).
            await verbs.ReachedAsync<LockPlayerTrade>().ConfigureAwait(true);
            await verbs.ReachedAsync<UnlockPlayerTrade>().ConfigureAwait(true);
            await verbs.ReachedAsync<ConfirmPlayerTrade>().ConfigureAwait(true);
            await verbs.ReachedAsync<CancelPlayerTrade>().ConfigureAwait(true);
            await verbs.MutatedAsync<AddCreativeItem>().ConfigureAwait(true);
            await verbs.MutatedAsync<SetCreativeSlot>().ConfigureAwait(true);
            await verbs.MutatedAsync<ClearCreativeBackpack>().ConfigureAwait(true);
            await verbs.AnsweredAsync<BuyAuction, AuctionOutcomeReply>().ConfigureAwait(true);
            await verbs.AnsweredAsync<CancelAuction, AuctionOutcomeReply>().ConfigureAwait(true);
            await verbs.AnsweredAsync<ClaimAuction, AuctionOutcomeReply>().ConfigureAwait(true);
            await verbs.AnsweredAsync<ClaimMail, MailNoticeEvent>().ConfigureAwait(true);
            await verbs.AnsweredAsync<DeleteMail, MailNoticeEvent>().ConfigureAwait(true);
            await verbs.AnsweredAsync<MarkMailRead, MailNoticeEvent>().ConfigureAwait(true);
            await verbs.AnsweredAsync<EnchantItem, EnchantItemReply>().ConfigureAwait(true);
            await verbs.AnsweredAsync<CleanseEnchant, EnchantItemReply>().ConfigureAwait(true);
            await verbs.AnsweredAsync<RerollEnchant, EnchantItemReply>().ConfigureAwait(true);
            await verbs.MutatedAsync<SetGem>().ConfigureAwait(true);
            await verbs.MutatedAsync<RemoveGem>().ConfigureAwait(true);
            await verbs.MutatedAsync<CutGem>().ConfigureAwait(true);
            await verbs.MutatedAsync<CombineGems>().ConfigureAwait(true);
            await verbs.AnsweredAsync<DrillSocket, DrillSocketReply>(p => p.Attempts = 1).ConfigureAwait(true);

            live.ShouldHaveSent(
                typeof(StartSkillTraining), typeof(SkipSkillTraining), typeof(CancelSkillTraining),
                typeof(ListAchievements), typeof(SelectTitle), typeof(ListBounties), typeof(AcceptBounty), typeof(ClaimBounty), typeof(AbandonBounty),
                typeof(AcceptQuest), typeof(TurnInQuest), typeof(TrackQuest), typeof(SkipQuest), typeof(DigTreasure), typeof(AbandonTreasureHunt),
                typeof(ViewRift), typeof(OpenRift), typeof(AnswerRift), typeof(LeaveRift), typeof(ViewTower), typeof(EnterTower), typeof(LeaveTower),
                typeof(StartNextTowerFloor),
                typeof(ClaimTowerReward), typeof(PlantCrop), typeof(WaterPlot), typeof(HarvestPlot), typeof(ClearPlot), typeof(ListWaystones),
                typeof(RenameWaystone), typeof(LockPlayerTrade), typeof(UnlockPlayerTrade), typeof(ConfirmPlayerTrade), typeof(CancelPlayerTrade),
                typeof(AddCreativeItem), typeof(SetCreativeSlot), typeof(ClearCreativeBackpack), typeof(BuyAuction), typeof(CancelAuction),
                typeof(ClaimAuction), typeof(ClaimMail), typeof(DeleteMail), typeof(MarkMailRead), typeof(EnchantItem), typeof(CleanseEnchant),
                typeof(RerollEnchant), typeof(SetGem), typeof(RemoveGem), typeof(CutGem), typeof(CombineGems), typeof(CombineAllGems), typeof(DrillSocket));

            // Six of each of the four Rift verbs at once: a budget per verb would let twenty through, one budget about five.
            int answered = await verbs.AnsweredWhenRefusedAsync<RiftChangedEvent>(async () =>
            {
                for (int i = 0; i < 6; i++)
                {
                    await verbs.SendAsync<ViewRift>().ConfigureAwait(true);
                    await verbs.SendAsync<OpenRift>().ConfigureAwait(true);
                    await verbs.SendAsync<AnswerRift>().ConfigureAwait(true);
                    await verbs.SendAsync<LeaveRift>().ConfigureAwait(true);
                }
            }).ConfigureAwait(true);
            answered.Should().BeLessThan(12, "the four verbs share one budget");
        }
    }

    private sealed class Verbs(LiveWorld live, TcpSession tcp)
    {
        public async Task SendAsync<TPacket>(Action<TPacket>? fill = null)
            where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
        {
            using PacketScope<TPacket> lease = PacketFactory<TPacket>.Acquire();
            fill?.Invoke(lease.Value);
            PacketHeader header = lease.Value.Header;
            header.SequenceId = tcp.NextSequenceId();
            lease.Value.Header = header;
            await tcp.SendAsync(lease.Value, tcp.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(true);
        }

        public async Task ReachedAsync<TPacket>(Action<TPacket>? fill = null)
            where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
        {
            await this.SendAsync(fill).ConfigureAwait(true);
            await live.UntilAsync(() => live.Server.Sent.Contains(typeof(TPacket)), typeof(TPacket).Name + " reaches its handler").ConfigureAwait(true);
        }

        public async Task AnsweredAsync<TPacket, TReply>(Action<TPacket>? fill = null)
            where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
            where TReply : PacketBase<TReply>, IPacketStaticOpcode, new()
        {
            int answers = 0;
            using IDisposable replies = tcp.On<TReply>(_ => Interlocked.Increment(ref answers));
            await this.SendAsync(fill).ConfigureAwait(true);
            await live.UntilAsync(() => Volatile.Read(ref answers) > 0, typeof(TPacket).Name + " is answered").ConfigureAwait(true);
        }

        public async Task MutatedAsync<TPacket>(Action<TPacket>? fill = null)
            where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
        {
            int answers = 0;
            using IDisposable replies = tcp.On<MutationResult>(reply =>
            {
                if (reply.RequestOpCode == TPacket.StaticOpCode)
                {
                    _ = Interlocked.Increment(ref answers);
                }
            });
            await this.SendAsync(fill).ConfigureAwait(true);
            await live.UntilAsync(() => Volatile.Read(ref answers) > 0, typeof(TPacket).Name + " is answered").ConfigureAwait(true);
        }

        // Sends, waits for the server to say "too fast", then counts the answers of a request sent after the burst.
        public async Task<int> AnsweredWhenRefusedAsync<TReply>(Func<Task> send)
            where TReply : PacketBase<TReply>, IPacketStaticOpcode, new()
        {
            int answered = 0;
            bool refused = false;
            using IDisposable replies = tcp.On<TReply>(_ => Interlocked.Increment(ref answered));
            using IDisposable directives = tcp.On<Directive>(directive => refused |= directive.Reason == ProtocolReason.RATE_LIMITED);
            await send().ConfigureAwait(true);
            await live.UntilAsync(() => Volatile.Read(ref refused), "the server refuses what is over the budget").ConfigureAwait(true);
            // The bounty board is asked after the burst, so every answer to the burst has arrived when it is answered.
            await this.AnsweredAsync<ListBounties, BountyBoardReply>().ConfigureAwait(true);
            return Volatile.Read(ref answered);
        }
    }
}
