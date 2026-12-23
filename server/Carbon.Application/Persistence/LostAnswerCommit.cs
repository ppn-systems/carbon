// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;

namespace Carbon.Application.Persistence;

/// <summary>Finds out what a commit did when its answer was lost (ADR-085, ADR-086): the reply waits until it is known.</summary>
internal static class LostAnswerCommit
{
    /// <summary>Asks the store until it answers, backing off up to five seconds.</summary>
    /// <param name="isCommitted">Looks the operation id up.</param>
    /// <param name="logFailure">Reports a failed look-up.</param>
    /// <param name="time">Clock of the back-off.</param>
    /// <returns>Whether the transaction committed.</returns>
    public static async Task<bool> ResolveAsync(Func<Task<bool>> isCommitted, Action<Exception> logFailure, TimeProvider time)
    {
        TimeSpan delay = TimeSpan.FromMilliseconds(100);
        while (true)
        {
            try
            {
                return await isCommitted().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                logFailure(ex);
                await Task.Delay(delay, time).ConfigureAwait(false);
                delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, TimeSpan.TicksPerSecond * 5));
            }
        }
    }
}
