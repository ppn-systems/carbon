// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Economy;
using Carbon.Host.Tests.ScriptedRun;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Nothing is made or lost by handing goods over, however the requests and their faults follow each other.</summary>
public sealed class HandoverSumTests
{
    private const int Handovers = 500;
    private const int TradeRequestWindowTicks = 61 * 20;

    [Fact]
    public async Task FiveHundredHandovers_DrawnFromAFixedSeed_LeaveTheSumOfGoodsAsItWas()
    {
        ManualClock clock = new(new DateTimeOffset(2026, 1, 5, 12, 0, 0, TimeSpan.Zero));
        using ScriptConfig config = new();
        GameEconomy economy = GameEconomy.LoadFromDirectory(config.Folder);
        TranscriptSink text = new();
        ScriptCast cast = new(clock, economy, scene: 21);
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);

        // Each pair is a request with one thing that stops it or goes wrong; every step of it is added up.
        (HandoverKind Kind, HandoverRefusal? Refusal, HandoverFailure Failure)[] cases =
        [
            .. Enum.GetValues<HandoverKind>().SelectMany(kind => HandoverRequests.RefusalsOf(kind)
                .Select(r => (kind, (HandoverRefusal?)r, HandoverFailure.None))),
            .. Enum.GetValues<HandoverKind>().SelectMany(kind => Enum.GetValues<HandoverFailure>()
                .Select(f => (kind, (HandoverRefusal?)null, f))),
        ];
        Random draw = new(344);
        using HandoverWorld first = await HandoverWorld.CreateAsync(text, clock, economy, database, cast).ConfigureAwait(true);
        HandoverRequests requests = await HandoverRequests.CreateAsync(first).ConfigureAwait(true);
        for (int i = 0; i < Handovers; i++)
        {
            (HandoverKind kind, HandoverRefusal? refusal, HandoverFailure failure) = cases[draw.Next(cases.Length)];

            // The guild's leader is every vault case's actor, and may ask for a trade only so often in a minute.
            if (refusal == HandoverRefusal.Trade && kind is HandoverKind.Deposit or HandoverKind.Withdraw or HandoverKind.Donate)
            {
                first.Stage.Step(TradeRequestWindowTicks);
            }

            await (refusal is { } why ? requests.RefuseAsync(kind, why) : requests.FailAsync(kind, failure)).ConfigureAwait(true);
        }

        SortedDictionary<uint, long> expected = await first.CountAsync("the last handover").ConfigureAwait(true);
        await first.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        using HandoverWorld next = await HandoverWorld.CreateAsync(text, clock, economy, database, cast, first).ConfigureAwait(true);

        // From the database alone: nothing is left in the memory of the server that handed the goods over.
        (await next.CountAsync("a restart").ConfigureAwait(true)).Should().Equal(expected);
    }
}
