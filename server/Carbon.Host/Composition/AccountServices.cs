// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Application.Identity;
using Carbon.Items.Catalog;
using Carbon.Progression.Config;
using Carbon.Progression.Races;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Composition;

/// <summary>The services behind the ways into an account, one each.</summary>
internal sealed record AccountServices(IAccountSignIn SignIn, IAccountRegistration Registration, IAccountCharacters Characters)
{
    /// <summary>
    /// Wires the services over one throttle, one hashing gate and one password checker, which the caller shares with
    /// password change.
    /// </summary>
    public static AccountServices Create(
        IAccountStore accounts,
        ICharacterStore characters,
        IRememberTokenStore rememberTokens,
        IPasswordHasher hasher,
        PasswordHashGate hashGate,
        PasswordChecker passwords,
        LoginAttemptGate attempts,
        SingleplayerAuthOptions singleplayer,
        ShutdownDoors doors,
        KickedAccounts kicked,
        TimeProvider time,
        Func<ItemRules> itemRules,
        Func<ProgressionConfig> progression,
        Func<RaceCatalog> races,
        DebugStarterKit debugKit,
        ILogger logger)
    {
        AccountSignIn signIn = new(
            accounts,
            passwords,
            attempts,
            new RememberTokenIssuer(rememberTokens, accounts, time),
            new PasswordRenewal(accounts, hasher, hashGate, logger),
            new SingleplayerAccounts(accounts, passwords, singleplayer, time),
            singleplayer,
            doors,
            kicked,
            time);
        AccountRegistration registration = new(accounts, characters, hasher, hashGate, attempts.Limiter, singleplayer, doors, time);
        return new AccountServices(signIn, registration, new AccountCharacters(characters, time, itemRules, progression, races, debugKit));
    }
}
