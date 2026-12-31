// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Desktop.Abstractions.Connection;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Desktop.Tests.Live;

/// <summary>A link cut in the middle of a world: the hero comes back where it was, with its bag, and acts again.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class LinkCutLiveTests(ITestOutputHelper output)
{
    /// <summary>How a link is lost.</summary>
    public enum Loss
    {
        /// <summary>Both ends see it close, and again in the second after the hero is back.</summary>
        BothEndsTwice,

        /// <summary>Nothing passes any more and nothing closes.</summary>
        Silent,

        /// <summary>The client's end closes; the server still believes in the old one.</summary>
        ServerUnaware,

        /// <summary>Both ends close, and the datagrams are lost with them.</summary>
        WithDatagrams,
    }

    [Theory]
    [InlineData(Loss.BothEndsTwice)]
    [InlineData(Loss.Silent)]
    [InlineData(Loss.ServerUnaware)]
    [InlineData(Loss.WithDatagrams)]
    public async Task CutLink_TheHeroComesBackAsItWas_AndActsAgain(Loss loss)
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            LoopbackRelay relay = new("127.0.0.94", live.Server.TcpPort, live.Server.UdpPort);
            await using (relay.ConfigureAwait(true))
            {
                uint log = live.Item("wood_log");
                (int x, int y) = live.SpawnTile(LiveWorld.Skyhaven);
                LiveHeroClient hero = await live.JoinAsync(
                    "alice", new HeroSeed { Tile = (x, y), Bag = bag => bag.SetSlot(3, new ItemSlot(log, 7)) }, relay.Port).ConfigureAwait(true);
                await live.UntilAsync(() => hero.Count(log) == 7 && hero.Client.IsUdpActive, "the bag and UDP").ConfigureAwait(true);
                Vector2 stood = hero.Position;
                string world = hero.Client.WorldId;
                int cuts = loss == Loss.BothEndsTwice ? 2 : 1;

                for (int cut = 0; cut < cuts; cut++)
                {
                    await this.CutAndReturnAsync(live, relay, hero, loss).ConfigureAwait(true);
                    hero.Client.Connection.MissesBeforeLoss.Should().Be(2, "in a world a silent link is given up soon");
                    hero.Client.WorldId.Should().Be(world);
                    hero.Position.Should().Be(stood);
                    hero.Count(log).Should().Be(7);
                }

                if (loss == Loss.WithDatagrams)
                {
                    hero.Client.IsUdpActive.Should().BeFalse("no bind gets through: the hero is back over TCP alone");
                    int answered = relay.DatagramAnswers;
                    relay.PassDatagrams();
                    await live.UntilAsync(
                        () => hero.Client.IsUdpActive && relay.DatagramAnswers > answered, "UDP comes back", limit: Eventually.Limit).ConfigureAwait(true);
                }

                hero.Notices.Count(IsReconnected).Should().Be(cuts, "the player is told once for every return");
                hero.Client.Bag.TryMoveInventorySlot(3, 5).Should().BeTrue();
                await live.UntilAsync(() => live.Server.Sent.Contains(typeof(MoveInventorySlot)), "the act reaches the server").ConfigureAwait(true);
                // Arrived is not applied: the handler queues the move after that, so ticks and saves go on until the stored bag has it.
                Carbon.Abstractions.Persistence.Identity.AccountRecord? account = await live.Database.Accounts.FindByUsernameAsync("ACCOUNT0").ConfigureAwait(true);
                Guid characterId = (await live.Database.Characters.ListByAccountAsync(account!.Id).ConfigureAwait(true))[0].Id;
                bool moved = false;
                await Eventually.UntilAsync(
                    () => moved,
                    "the server did what the returned hero asked",
                    async () =>
                    {
                        await live.Server.StepAsync().ConfigureAwait(true);
                        await live.Worlds.FlushDirtyPersistenceAsync().ConfigureAwait(true);
                        CharacterRecord? saved = await live.Database.Characters.FindByIdAsync(characterId).ConfigureAwait(true);
                        moved = saved is not null && Stored(saved).GetSlot(5).ItemId == log;
                    }).ConfigureAwait(true);
                await hero.Client.LogoutAsync().ConfigureAwait(true);
                hero.Client.Connection.MissesBeforeLoss.Should().Be(4, "signed out, nothing brings a lost link back");
            }
        }
    }

    private async Task CutAndReturnAsync(LiveWorld live, LoopbackRelay relay, LiveHeroClient hero, Loss loss)
    {
        int opened = relay.Opened;
        int told = hero.Notices.Count(IsReconnected);
        List<SessionLinkState> shown = [];
        Stopwatch clock = Stopwatch.StartNew();
        switch (loss)
        {
            case Loss.Silent:
                relay.Silence();
                break;
            case Loss.ServerUnaware:
                relay.CutClientSide();
                break;
            case Loss.WithDatagrams:
                relay.LoseDatagrams();
                relay.Cut();
                break;
            case Loss.BothEndsTwice:
            default:
                relay.Cut();
                break;
        }

        await live.UntilAsync(
            () =>
            {
                shown.Add(hero.Client.LinkState);
                return relay.Opened > opened && hero.Client.LinkState == SessionLinkState.Online
                    && (loss == Loss.WithDatagrams || hero.Client.IsUdpActive)
                    && hero.Notices.Count(IsReconnected) > told;
            },
            "the hero is back",
            // A silent link is only known to be lost after 10 seconds without an answer.
            limit: loss == Loss.Silent ? Eventually.Limit : null).ConfigureAwait(true);

        output.WriteLine($"{loss}: back after {clock.ElapsedMilliseconds} ms, {relay.Opened - opened} connection(s)");
        shown.Should().OnlyContain(
            state => state == SessionLinkState.Online || state == SessionLinkState.Reconnecting,
            "a hero that is not back yet is being brought back, and the player is told so");
    }

    private static bool IsReconnected(HudNotice notice) => notice.Text == GameText.Get("net.reconnected");

    private static InventoryContainer Stored(CharacterRecord record)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        InventoryBinaryCodec.TryDeserializeInto(record.InventoryBlob, bag).Should().BeTrue();
        return bag;
    }
}
