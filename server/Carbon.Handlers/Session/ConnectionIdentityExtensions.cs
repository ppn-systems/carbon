// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Abstractions.Networking;

namespace Carbon.Handlers.Session;

/// <summary>
/// Stores and reads the authenticated account ID directly on Nalix <see cref="IConnection.UserId"/>,
/// eliminating process-wide static connection-to-account maps while inheriting Nalix connection teardown.
/// </summary>
public static class ConnectionIdentityExtensions
{
    /// <summary>Associates the connection with an authenticated account ID.</summary>
    /// <param name="connection">Active Nalix connection.</param>
    /// <param name="accountId">Authenticated account ID.</param>
    public static void SetAccountId(this IConnection connection, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(connection);
        connection.UserId = accountId.ToString("N");
    }

    /// <summary>Attempts to resolve the authenticated account ID stored on the connection.</summary>
    /// <param name="connection">Active Nalix connection.</param>
    /// <param name="accountId">Resolved account ID when authenticated.</param>
    /// <returns><see langword="true"/> when a valid non-empty account ID is bound; otherwise <see langword="false"/>.</returns>
    public static bool TryGetAccountId(this IConnection connection, out Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(connection);
        string? raw = connection.UserId;
        if (string.IsNullOrEmpty(raw))
        {
            accountId = Guid.Empty;
            return false;
        }

        if (Guid.TryParseExact(raw, "N", out accountId) || Guid.TryParse(raw, out accountId))
        {
            return accountId != Guid.Empty;
        }

        accountId = Guid.Empty;
        return false;
    }

    /// <summary>Clears any authenticated account ID bound to the connection.</summary>
    /// <param name="connection">Active Nalix connection.</param>
    public static void ClearAccountId(this IConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        connection.UserId = string.Empty;
    }
}
