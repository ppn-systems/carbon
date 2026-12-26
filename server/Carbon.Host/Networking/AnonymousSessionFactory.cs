// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Sessions;
using Nalix.Abstractions.Security;

namespace Carbon.Host.Networking;

/// <summary>
/// Keeps who was signed in out of the sessions Nalix stores for a transport resume (ADR-127 D6). A resumed connection
/// gets its keys back and nothing else, so a password change or a ban leaves no way back in through a connection that
/// had dropped. The game's client resumes none; whoever does has to sign in.
/// </summary>
internal sealed class AnonymousSessionFactory(ISessionFactory inner) : ISessionFactory
{
    private readonly ISessionFactory _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    /// <inheritdoc/>
    public SessionEntry CreateSession(IConnection connection)
    {
        SessionEntry entry = _inner.CreateSession(connection);
        entry.Snapshot.UserId = string.Empty;
        if (entry.Snapshot.Level > PermissionLevel.ESTABLISHED)
        {
            entry.Snapshot.Level = PermissionLevel.ESTABLISHED;
        }
        return entry;
    }
}
