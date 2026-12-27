// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Economy;
using Carbon.Testing;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// The refusals and failures of every handover (prompt 344): each request of the auction house, the mail and the guild
/// vault is refused for every reason it has, fails in its store, loses its answer, and outlives its player or its world.
/// After each the script writes everything anybody holds, and the sum of it has not changed.
/// </summary>
internal sealed class HandoverScene(TranscriptSink text, ManualClock clock, GameEconomy economy)
{
    private readonly ScriptCast _cast = new(clock, economy, scene: 20);

    public async Task PlayAsync(ICollection<string> marks)
    {
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        using HandoverWorld first = await HandoverWorld.CreateAsync(text, clock, economy, database, _cast).ConfigureAwait(false);
        HandoverRequests requests = await HandoverRequests.CreateAsync(first).ConfigureAwait(false);

        foreach (HandoverKind kind in Enum.GetValues<HandoverKind>())
        {
            foreach (HandoverRefusal refusal in HandoverRequests.RefusalsOf(kind))
            {
                await requests.RefuseAsync(kind, refusal).ConfigureAwait(false);
            }

            foreach (HandoverFailure failure in Enum.GetValues<HandoverFailure>())
            {
                await requests.FailAsync(kind, failure).ConfigureAwait(false);
            }
        }

        SortedDictionary<uint, long> expected = await requests.CloseBeforeTheCommitsAsync().ConfigureAwait(false);
        HandoverWorld last = first;
        try
        {
            foreach (HandoverKind kind in (HandoverKind[])[HandoverKind.Create, HandoverKind.Send, HandoverKind.Deposit])
            {
                last = await this.RestartAsync(database, last, first, expected).ConfigureAwait(false);
                HandoverRequests after = await HandoverRequests.CreateAsync(last, requests.Warden).ConfigureAwait(false);
                expected = await after.CloseAfterTheCommitAsync(kind).ConfigureAwait(false);
            }

            last = await this.RestartAsync(database, last, first, expected).ConfigureAwait(false);
        }
        finally
        {
            if (last != first)
            {
                last.Dispose();
            }
        }

        foreach (string mark in (string[])
            [
                "handover Create Away", "handover Buy FullBag", "handover ClaimLetter PurseFull", "handover Withdraw SlotChanged",
                "handover Donate Trade", "handover Deposit LeftRefused", "handover Send BackCommitted", "handover closing",
                "Result=StorageFailed", "OutOfReach", "BagFull", "WalletFull", "NotEnoughGold", "SlotChanged",
            ])
        {
            marks.Add(mark);
        }
    }

    // The next server of the same database, which holds what the closed one left and no more.
    private async Task<HandoverWorld> RestartAsync(
        TestDatabase database, HandoverWorld closed, HandoverWorld first, SortedDictionary<uint, long> expected)
    {
        text.Note("handover restart");
        HandoverWorld next = await HandoverWorld.CreateAsync(text, clock, economy, database, _cast, closed).ConfigureAwait(false);
        if (closed != first)
        {
            closed.Dispose();
        }

        await next.CountAsync("a restart", expected).ConfigureAwait(false);
        return next;
    }
}
