// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Permissions;
using Carbon.Contracts.Identity.Characters;
using Microsoft.Extensions.Logging;

namespace Carbon.Hosting.Identity;

/// <summary>
/// Creates every listed owner account that does not exist yet before anybody can connect, so that no stranger can
/// register an owner's name (ADR-137).
/// </summary>
internal sealed class OwnerAccountProvisioner(
    AccountStore accounts,
    IPasswordHasher hasher,
    OwnerPasswordFile file,
    TimeProvider time,
    ILogger logger)
{
    /// <summary>The characters of a new password: none that is taken for another when typed from the file.</summary>
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";

    internal const int PasswordLength = 32;

    /// <summary>Creates the missing accounts of <paramref name="owners"/> and logs who the owners are.</summary>
    public async Task ProvisionAsync(IReadOnlyList<string> owners, CancellationToken ct = default)
    {
        foreach (string name in owners)
        {
            await this.ProvisionAsync(name, ct).ConfigureAwait(false);
        }

        if (owners.Count > 0 && logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Owner accounts: {Owners}.", string.Join(", ", owners));
        }
    }

    private async Task ProvisionAsync(string name, CancellationToken ct)
    {
        if (!OwnerAccountList.IsRegistrable(name))
        {
            logger.LogWarning("Owner account {Account} is skipped: no player could register this name.", name);
            return;
        }

        if (!OwnerAccountList.DesktopCanSignIn(name))
        {
            logger.LogWarning(
                "Owner account {Account}: the desktop client cannot sign in with this name; it takes {Min} to {Max} letters and digits.",
                name,
                CharacterNameRules.MinLength,
                CharacterNameRules.MaxLength);
        }

        string normalized = name.ToUpperInvariant();
        if (await accounts.FindByUsernameAsync(normalized, ct).ConfigureAwait(false) is not null)
        {
            return;
        }

        string password = RandomNumberGenerator.GetString(Alphabet, PasswordLength);
        PasswordVerifier verifier = hasher.Hash(password);

        // The file first: an account whose password nobody has would keep the owner out for good.
        string path = file.Write(name, password);
        AccountRecord account = new(Guid.NewGuid(), name, normalized, verifier, time.GetUtcNow(), IsBanned: false);
        if (!await accounts.TryCreateAsync(account, ct).ConfigureAwait(false))
        {
            file.Delete(name);
            return;
        }

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Created owner account {Account}; its password is in {Path}. Sign in, change it under Settings, Account, and delete the file.",
                name,
                path);
        }
    }
}
