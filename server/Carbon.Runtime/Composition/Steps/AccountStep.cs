// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.Identity.Characters;
using Carbon.Application.Identity.Passwords;
using Carbon.Application.Identity.Security;
using Carbon.Application.World;
using Carbon.Runtime.Composition.Accounts;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Launch;
using Carbon.Runtime.Security;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Composition.Steps;

/// <summary>Builds sign-in, registration, characters and password change over one throttle and one hashing gate.</summary>
internal static class AccountStep
{
    /// <summary>Creates the account services. The caller closes what comes back.</summary>
    public static ServerAccounts Create(ServerSettings settings, ServerStores stores, ServerWorlds worlds, ILogger logger)
    {
        ServerLaunch launch = settings.Launch;
        WorldDirectory world = worlds.Directory;
        // Sign-in and password change count wrong passwords together and hash behind one gate.
        Pbkdf2PasswordHasher hasher = new();
        PasswordHashGate hashGate = new();
        PasswordServices passwords = new(hasher, hashGate, new PasswordChecker(hasher, hashGate));
        SignInRules rules = new(
            new LoginAttemptGate(new LoginRateLimiter(launch.Accounts.MaxRegistrationsPerAddress), TimeProvider.System),
            worlds.Door,
            launch.Singleplayer?.Secret,
            worlds.Doors,
            new KickedAccounts(TimeProvider.System),
            TimeProvider.System);
        AccountStores accounts = new(stores.Database.Accounts, stores.Database.Characters, stores.Database.RememberTokens);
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

        return new ServerAccounts
        {
            Services = AccountServices.Create(accounts, passwords, rules, content, logger),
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
