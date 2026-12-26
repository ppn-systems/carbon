// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;

namespace Carbon.Application.Persistence;

/// <summary>
/// A commit whose answer may be lost (ADR-085, ADR-086): when it fails, the store is asked until it says what happened,
/// and only then is there an answer.
/// </summary>
internal static class LostAnswerCommit
{
    /// <summary>Commits; when the answer is lost, asks the store until it answers, backing off up to five seconds.</summary>
    /// <param name="commit">Commits and says what came of it.</param>
    /// <param name="isCommitted">Looks the operation id up.</param>
    /// <param name="answer">What the commit came to, from whether it was found.</param>
    /// <param name="logFailure">Reports a failed commit or look-up.</param>
    /// <param name="time">Clock of the back-off.</param>
    public static async Task<TResult> CommitAsync<TResult>(
        Func<Task<TResult>> commit, Func<Task<bool>> isCommitted, Func<bool, TResult> answer, Action<Exception> logFailure, TimeProvider time)
    {
        try
        {
            return await commit().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logFailure(ex);
        }

        TimeSpan delay = TimeSpan.FromMilliseconds(100);
        while (true)
        {
            try
            {
                return answer(await isCommitted().ConfigureAwait(false));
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
