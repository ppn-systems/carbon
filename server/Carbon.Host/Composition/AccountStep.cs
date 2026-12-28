// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.Identity;
using Carbon.Application.World;
using Carbon.Infrastructure.Configuration;
using Carbon.Infrastructure.Security;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Composition;

/// <summary>Builds sign-in, registration, characters and password change over one throttle and one hashing gate.</summary>
internal static class AccountStep
{
    /// <summary>Creates the account services. The caller closes what comes back.</summary>
    public static HostAccounts Create(HostSettings settings, HostStores stores, HostWorlds worlds, ILogger logger)
    {
        ServerLaunch launch = settings.Launch;
        WorldDirectory world = worlds.Directory;
        // Sign-in and password change count wrong passwords together and hash behind one gate.
        Pbkdf2PasswordHasher hasher = new();
        PasswordHashGate hashGate = new();
        PasswordTools passwords = new(hasher, hashGate, new PasswordChecker(hasher, hashGate));
        SignInRules rules = new(
            new LoginAttemptGate(new LoginRateLimiter(launch.Accounts.MaxRegistrationsPerAddress), TimeProvider.System),
            worlds.Door,
            launch.Singleplayer?.Secret,
            worlds.Doors,
            new KickedAccounts(TimeProvider.System),
            TimeProvider.System);
        AccountStores accounts = new(stores.Stores.Accounts, stores.Stores.Characters, stores.Stores.RememberTokens);
        NewCharacterContent content = new(
            () => world.DefaultWorld.ItemRules,
            () => world.DefaultWorld.Progression,
            () => world.DefaultWorld.Races,
            new DebugStarterKit
            {
                ForgeKit = launch.Debug.UseForgeKit,
                PetKit = launch.Debug.UsePetKit,
                StarterItems = launch.Debug.StarterItems,
                WornGear = launch.Debug.UseWornGear,
                WornGearPercents = launch.Debug.WornGearPercents,
                ArmorFxLevel = launch.Debug.ArmorFxLevel,
                ArmorFxLines = launch.Debug.ArmorFxLines,
            });

        HouseholdHeroes household = new(
            accounts.Accounts, worlds.Door, worlds.Shared.Household, launch.Singleplayer?.Rules.IsOneLife == true);

        return new HostAccounts
        {
            Services = AccountServices.Create(accounts, passwords, rules, content, household, logger),
            Passwords = new PasswordChangeService(
                accounts.Accounts,
                hasher,
                passwords.Checker,
                accounts.RememberTokens,
                rules.Attempts,
                hashGate,
                rules.Kicked,
                worlds.Wire.Transports,
                TimeProvider.System,
                logger,
                worlds.Door),
            Stores = accounts,
            Hasher = hasher,
            HashGate = hashGate,
            Kicked = rules.Kicked,
        };
    }
}
