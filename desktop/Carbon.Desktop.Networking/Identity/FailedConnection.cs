// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Identity;

/// <summary>What happens to the link when a request that opened it got no answer.</summary>
internal static class FailedConnection
{
    /// <summary>
    /// Drops the link the failed request used; a connect that failed left none. A server that said it is busy is not an
    /// error to log.
    /// </summary>
    public static async Task DropAsync(ServerConnection connection, TcpSession? used, Exception failure)
    {
        if (used is not null)
        {
            await connection.DropAsync(used).ConfigureAwait(false);
        }

        if (failure is not ServerBusyException)
        {
            // The exception text names sockets and addresses: log it for developers, show the player plain words.
            await Console.Error.WriteLineAsync($"[Auth] Connection failed: {failure.Message}").ConfigureAwait(false);
        }
    }
}
