// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Identity;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Infrastructure.Persistence;
using Carbon.Infrastructure.Security;

namespace Carbon.LoadBots;

/// <summary>
/// Creates accounts in the throw-away world of a host that has just started. A server takes only a few registrations from one
/// address, and every bot has the same address.
/// </summary>
internal static class AccountSeeder
{
    /// <summary>
    /// Bots that register over the protocol: what the server allows one address in ten minutes (<c>LoginRateLimiter</c>).
    /// </summary>
    public const int RegisteredOverTheWire = 5;

    public static async Task SeedAsync(string connectionString, IReadOnlyList<string> names, string password, int hashIterations, CancellationToken ct)
    {
        using PersistenceStores stores = PersistenceStoreFactory.Create(DatabaseProvider.Sqlite, connectionString);
        await stores.Schema.EnsureAsync(ct).ConfigureAwait(false);
        using AuthService auth = new(stores.Accounts, stores.Characters, new Pbkdf2PasswordHasher(hashIterations));
        for (int i = 0; i < names.Count; i++)
        {
            // Without a client address the registration is the operator's own and is not counted against one.
            AuthOutcome outcome = await auth.RegisterAsync(names[i], password, WireProtocol.Version, clientAddress: null, ct).ConfigureAwait(false);
            if (outcome.Status != AuthStatus.Ok)
            {
                throw new InvalidOperationException($"Could not create the account '{names[i]}': {outcome.Status}.");
            }
        }
    }
}
