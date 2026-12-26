// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Mail;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Lifecycle;

/// <summary>
/// Asks the auction and the mail to delete what ended 7 days ago or earlier, once after the start and then every 6 hours,
/// off the tick (ADR-175 D6). A stop cancels a sweep that runs; the next server sweeps again.
/// </summary>
internal sealed class FinishedBusinessSweep
{
    /// <summary>How long finished business is kept.</summary>
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(7);

    /// <summary>How long after one sweep the next begins.</summary>
    public static readonly TimeSpan Every = TimeSpan.FromHours(6);

    private readonly IAuctionStore _auction;
    private readonly IMailStore _mail;
    private readonly ILogger _logger;
    private readonly TimeProvider _time;
    private readonly CancellationToken _stopping;
    private long? _last;

    /// <summary>Initializes a new instance of the <see cref="FinishedBusinessSweep"/> class.</summary>
    /// <param name="auction">The auction's rows.</param>
    /// <param name="mail">The mail's rows.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="time">Clock.</param>
    /// <param name="stopping">Cancelled once the server stops.</param>
    public FinishedBusinessSweep(IAuctionStore auction, IMailStore mail, ILogger logger, TimeProvider time, CancellationToken stopping = default)
    {
        _auction = auction ?? throw new ArgumentNullException(nameof(auction));
        _mail = mail ?? throw new ArgumentNullException(nameof(mail));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _stopping = stopping;
    }

    /// <summary>Completes when the last sweep that has begun has ended or given up. Never faults.</summary>
    public Task Running { get; private set; } = Task.CompletedTask;

    /// <summary>Begins a sweep when its time has come. Call from one thread.</summary>
    public void Step()
    {
        bool due = _last is not { } last || _time.GetElapsedTime(last) >= Every;
        if (!due || !this.Running.IsCompleted || _stopping.IsCancellationRequested)
        {
            return;
        }

        _last = _time.GetTimestamp();

        // SQLite works on the caller's thread, which counts the stop down.
        this.Running = Task.Run(this.SweepAsync, CancellationToken.None);
    }

    private async Task SweepAsync()
    {
        try
        {
            long before = (_time.GetUtcNow() - KeptFor).ToUnixTimeMilliseconds();
            await _auction.SweepAsync(before, _stopping).ConfigureAwait(false);
            await _mail.SweepAsync(before, _stopping).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            // Given up for the stop.
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Deleting finished auctions and mail operations failed; it is tried again in {Hours} h.", Every.TotalHours);
        }
    }
}
