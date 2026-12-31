// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Application.Social.State;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Social;

/// <summary>Writes the queued friend and guild saves, during the run and at shutdown.</summary>
public sealed partial class SocialFlushing
{
    private static readonly TimeSpan s_shutdownPause = TimeSpan.FromSeconds(1);

    private readonly SocialState _state;
    private readonly TimeProvider _time;

    internal SocialFlushing(SocialState state, TimeProvider time)
    {
        _state = state;
        _time = time;
    }

    /// <summary>Gets how many friend and guild saves are queued and not yet written.</summary>
    public int QueuedSaveCount => _state.Saves.Count;

    /// <summary>Writes the queued saves, trying a failed one again (the regular flush of the host).</summary>
    /// <returns>A task that completes when every save that could be tried was.</returns>
    public async Task FlushAsync() => await _state.DrainSavesAsync(retry: true).ConfigureAwait(false);

    /// <summary>
    /// Flushes until every queued save is stored, for at most <paramref name="limit"/> (shutdown); what is left then is
    /// lost and logged.
    /// </summary>
    /// <param name="limit">The share of a stop the host gives it (ADR-175 D3).</param>
    /// <returns>A task that completes when the queue is empty or the time is up.</returns>
    public async Task FlushAllAsync(TimeSpan limit)
    {
        DateTimeOffset end = _time.GetUtcNow() + limit;
        for (TimeSpan left = limit; left > TimeSpan.Zero; left = end - _time.GetUtcNow())
        {
            try
            {
                // A store call that hangs must not hold the shutdown.
                await this.FlushAsync().WaitAsync(left, _time).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                break;
            }

            if (_state.Saves.IsEmpty)
            {
                return;
            }

            await Task.Delay(s_shutdownPause, _time).ConfigureAwait(false);
        }

        LogUnwritten(_state.Logger, _state.Saves.Count);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "{Count} friend or guild saves were not written before shutdown.")]
    private static partial void LogUnwritten(ILogger logger, int count);
}
