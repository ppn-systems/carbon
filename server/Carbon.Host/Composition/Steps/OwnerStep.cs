// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Application.Permissions;
using Carbon.Host.Identity;
using Microsoft.Extensions.Logging;
using Nalix.Environment.Configuration;

namespace Carbon.Host.Composition.Steps;

/// <summary>Creates the accounts of the listed owners of a public server.</summary>
internal static class OwnerStep
{
    /// <summary>Provisions the owners; a local world has none.</summary>
    public static async Task ProvisionAsync(HostSettings settings, HostStores stores, HostAccounts accounts, ILogger logger)
    {
        if (settings.Launch.Singleplayer is not null)
        {
            return;
        }

        // Before anybody can connect: until the account exists, any client could register an owner's name (ADR-137).
        string settingsDirectory = Path.GetDirectoryName(Path.GetFullPath(ConfigurationManager.Instance.ConfigFilePath))!;
        await new OwnerAccountProvisioner(stores.Database.Accounts, accounts.Hasher, new OwnerPasswordFile(settingsDirectory), TimeProvider.System, logger)
            .ProvisionAsync(OwnerAccountList.Parse(settings.Launch.Accounts.Owners))
            .ConfigureAwait(false);
    }
}
