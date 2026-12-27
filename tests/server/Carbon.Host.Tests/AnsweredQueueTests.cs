// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World.Commands;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class AnsweredQueueTests
{
    private const int Refused = -1;
    private const int Full = -2;

    [Fact]
    public async Task Drain_AnswersInArrivalOrder()
    {
        AnsweredQueue<int, int> queue = new();
        List<int> ran = [];
        Task<int> first = queue.SubmitAsync(1).AsTask();
        Task<int> second = queue.SubmitAsync(2).AsTask();

        queue.Drain(request =>
        {
            ran.Add(request);
            return request * 10;
        });

        ran.Should().Equal(1, 2);
        (await Answer(first).ConfigureAwait(true)).Should().Be(10);
        (await Answer(second).ConfigureAwait(true)).Should().Be(20);
        queue.Count.Should().Be(0);
    }

    [Fact]
    public void Drain_RequestSubmittedWhileItRuns_WaitsForTheNextTick()
    {
        AnsweredQueue<int, int> queue = new();
        Task<int>? later = null;
        _ = queue.SubmitAsync(1).AsTask();
        int runs = 0;

        queue.Drain(request =>
        {
            runs++;
            later ??= queue.SubmitAsync(2).AsTask();
            return request;
        });

        runs.Should().Be(1, "the budget is taken when the drain starts");
        later!.IsCompleted.Should().BeFalse();
        queue.Count.Should().Be(1);
    }

    [Fact]
    public async Task Drain_FailingRequest_FaultsItsOwnCallerOnly()
    {
        AnsweredQueue<int, int> queue = new();
        Task<int> failing = queue.SubmitAsync(1).AsTask();
        Task<int> other = queue.SubmitAsync(2).AsTask();

        queue.Drain(request => request == 1 ? throw new InvalidOperationException("broken") : request);

        await FluentActions.Awaiting(() => Answer(failing)).Should().ThrowAsync<InvalidOperationException>().ConfigureAwait(true);
        (await Answer(other).ConfigureAwait(true)).Should().Be(2);
    }

    [Fact]
    public async Task Close_AnswersWhatWaitsAndWhatComesLater_WithoutRunningEither()
    {
        AnsweredQueue<int, int> queue = new();
        Task<int> waiting = queue.SubmitAsync(1).AsTask();

        queue.Close(Refused);
        queue.Close(99);
        Task<int> late = queue.SubmitAsync(2).AsTask();
        int runs = 0;
        queue.Drain(request => ++runs);

        (await Answer(waiting).ConfigureAwait(true)).Should().Be(Refused);
        (await Answer(late).ConfigureAwait(true)).Should().Be(Refused, "a second close keeps the first refusal");
        runs.Should().Be(0);
        queue.Count.Should().Be(0);
    }

    [Fact]
    public async Task Close_WhileADrainRuns_RunsNothingAfterIt()
    {
        AnsweredQueue<int, int> queue = new();
        Task<int> first = queue.SubmitAsync(1).AsTask();
        Task<int> second = queue.SubmitAsync(2).AsTask();

        queue.Drain(request =>
        {
            queue.Close(Refused);
            return request;
        });

        (await Answer(first).ConfigureAwait(true)).Should().Be(1);
        (await Answer(second).ConfigureAwait(true)).Should().Be(Refused);
    }

    [Fact]
    public async Task SubmitAsync_OverTheLimitOfAConnection_AnswersAtOnce_AndTheDrainGivesPlacesBack()
    {
        AnsweredQueue<ulong, int> queue = new(new ConnectionWaitingLimit<ulong, int>(static id => id, Full));
        for (int i = 0; i < WaitingRequests.Limit; i++)
        {
            _ = queue.SubmitAsync(7UL).AsTask();
        }

        (await Answer(queue.SubmitAsync(7UL).AsTask()).ConfigureAwait(true)).Should().Be(Full);
        queue.SubmitAsync(8UL).AsTask().IsCompleted.Should().BeFalse("the limit is each connection's own");
        queue.Drain(static request => 0);

        queue.SubmitAsync(7UL).AsTask().IsCompleted.Should().BeFalse();
    }

    [Fact]
    public async Task Close_RacingSubmits_AnswersEveryRequest()
    {
        const int Rounds = 500;
        const int PerRound = 32;
        for (int round = 0; round < Rounds; round++)
        {
            AnsweredQueue<int, int> queue = new();
            Task<int>[] answers = new Task<int>[PerRound];
            using Barrier start = new(2);
            Task submit = Task.Run(() =>
            {
                start.SignalAndWait();
                for (int i = 0; i < PerRound; i++)
                {
                    answers[i] = queue.SubmitAsync(i).AsTask();
                }
            });
            Task close = Task.Run(() =>
            {
                start.SignalAndWait();
                queue.Close(Refused);
            });

            await Eventually.CompletesAsync(Task.WhenAll(submit, close), "both threads end").ConfigureAwait(true);
            int[] all = await Eventually.CompletesAsync(Task.WhenAll(answers), $"no request is lost in round {round}").ConfigureAwait(true);
            all.Should().OnlyContain(answer => answer == Refused);
            queue.Count.Should().Be(0);
        }
    }

    private static Task<int> Answer(Task<int> task) => Eventually.CompletesAsync(task, "the queue answers");
}
