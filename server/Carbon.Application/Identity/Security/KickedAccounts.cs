// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;

namespace Carbon.Application.Identity.Security;

/// <summary>
/// Accounts that <c>/kick</c> keeps out for a moment, or the client's automatic sign-in would bring the player straight
/// back. Memory only: a restart forgets every mark, and bans are the lasting form.
/// </summary>
public sealed class KickedAccounts(TimeProvider time)
{
    /// <summary>How long a kicked account cannot sign in.</summary>
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(60);

    private readonly TimeProvider _time = time ?? throw new ArgumentNullException(nameof(time));
    private readonly ConcurrentDictionary<Guid, DateTimeOffset> _until = new();

    /// <summary>Keeps <paramref name="accountId"/> out for <see cref="Duration"/> from now.</summary>
    public void Mark(Guid accountId) => _until[accountId] = _time.GetUtcNow() + Duration;

    /// <summary>Gets whether <paramref name="accountId"/> is still kept out.</summary>
    public bool Contains(Guid accountId)
    {
        if (!_until.TryGetValue(accountId, out DateTimeOffset until))
        {
            return false;
        }

        if (_time.GetUtcNow() < until)
        {
            return true;
        }

        // Only the mark that expired: a second kick may have replaced it meanwhile.
        _ = _until.TryRemove(new(accountId, until));
        return false;
    }
}
