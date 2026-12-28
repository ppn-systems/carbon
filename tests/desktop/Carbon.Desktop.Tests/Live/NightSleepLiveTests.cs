// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Application.World;
using Carbon.Contracts.Maps.Days;
using Carbon.Contracts.Maps.Days.C2S;
using Carbon.Contracts.Maps.Days.S2C;
using Carbon.Desktop.Networking.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>Sleeping until dawn over the wire (ADR-200 D5): a server refuses it, and no night passes.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class NightSleepLiveTests
{
    private const int TickRate = 30;

    [Fact]
    public async Task SleepUntilDawn_OnAServer_IsRefused()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            LiveHeroClient hero = await live.JoinAsync("alice", new HeroSeed { Tile = live.SpawnTile(LiveWorld.Skyhaven) }).ConfigureAwait(true);
            float before = Hour(live.World(LiveWorld.Skyhaven));

            // A server never offers the night; the client is made to ask all the same.
            NightSleepSession sleep = (NightSleepSession)hero.Client.Pose.Sleep;
            using NightSleepChangedEvent offer = new() { State = NightSleepState.Offered };
            sleep.OnNightSleepChangedEvent(offer);
            sleep.TrySleep().Should().BeTrue();

            await live.UntilAsync(() => live.Server.Sent.Contains(typeof(SleepUntilDawn)), "the request arrives").ConfigureAwait(true);
            ulong arrived = live.Worlds.CurrentTick;
            await live.UntilAsync(() => live.Worlds.CurrentTick > arrived + (2UL * TickRate), "a doze would be over").ConfigureAwait(true);
            live.ShouldHaveSent(typeof(SleepUntilDawn));
            Hour(live.World(LiveWorld.Skyhaven)).Should().BeApproximately(before, 2f, "no night was skipped");
        }
    }

    private static float Hour(AuthoritativeWorld world) =>
        world.Features.Environment.ComputeTimeOfDayHours(world.CurrentTick, TickRate);
}
