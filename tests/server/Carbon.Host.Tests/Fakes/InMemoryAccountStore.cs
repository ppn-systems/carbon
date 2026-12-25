// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;

namespace Carbon.Host.Tests.Fakes;

/// <summary>Accounts in a dictionary, for the command tests.</summary>
internal sealed class InMemoryAccountStore : IAccountStore
{
    public Task<bool> TryChangePasswordAsync(Guid accountId, PasswordVerifier expected, PasswordVerifier verifier, CancellationToken ct = default) =>
        Task.FromResult(false);

    public Task<bool> TryRenewPasswordAsync(Guid accountId, PasswordVerifier expected, PasswordVerifier renewed, CancellationToken ct = default) =>
        Task.FromResult(false);

    private readonly Dictionary<Guid, AccountRecord> _byId = [];
    private readonly Dictionary<string, Guid> _byName = new(StringComparer.Ordinal);

    public Task<AccountRecord?> FindByUsernameAsync(string normalizedUsername, CancellationToken ct = default) =>
        Task.FromResult(_byName.TryGetValue(normalizedUsername, out Guid id) && _byId.TryGetValue(id, out AccountRecord? r) ? r : null);

    public Task<AccountRecord?> FindByIdAsync(Guid accountId, CancellationToken ct = default) =>
        Task.FromResult(_byId.TryGetValue(accountId, out AccountRecord? r) ? r : null);

    public Task<AccountRecord?> FindStoredByIdAsync(Guid accountId, CancellationToken ct = default) => this.FindByIdAsync(accountId, ct);

    public Task<bool> TryCreateAsync(AccountRecord account, CancellationToken ct = default)
    {
        if (_byName.ContainsKey(account.NormalizedUsername))
        {
            return Task.FromResult(false);
        }

        _byId[account.Id] = account;
        _byName[account.NormalizedUsername] = account.Id;
        return Task.FromResult(true);
    }

    public Task<bool> SetBannedAsync(Guid accountId, bool isBanned, CancellationToken ct = default)
    {
        if (!_byId.TryGetValue(accountId, out AccountRecord? existing))
        {
            return Task.FromResult(false);
        }

        _byId[accountId] = existing with { IsBanned = isBanned };
        return Task.FromResult(true);
    }

    public Task<bool> SetRoleAsync(Guid accountId, string roleId, CancellationToken ct = default)
    {
        if (!_byId.TryGetValue(accountId, out AccountRecord? existing))
        {
            return Task.FromResult(false);
        }

        _byId[accountId] = existing with { RoleId = roleId };
        return Task.FromResult(true);
    }
}
