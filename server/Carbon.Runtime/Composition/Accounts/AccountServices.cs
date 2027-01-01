// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Identity;
using Carbon.Application.Identity;
using Carbon.Application.Identity.Characters;
using Carbon.Application.Identity.Passwords;
using Carbon.Application.Identity.Security;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Composition.Accounts;

/// <summary>The services behind the ways into an account, one each.</summary>
internal sealed record AccountServices(
    IAccountSignIn SignIn,
    IRememberTokens RememberTokens,
    IAccountRegistration Registration,
    IAccountCharacters Characters)
{
    /// <summary>
    /// Wires the services over one throttle, one hashing gate and one password checker, which the caller shares with
    /// password change.
    /// </summary>
    public static AccountServices Create(
        AccountStores stores,
        PasswordServices passwords,
        SignInRules rules,
        NewCharacterContent content,
        ILogger logger)
    {
        RememberTokenIssuer tokens = new(stores.RememberTokens, stores.Accounts, rules.Time, rules.Door);
        AccountSignIn signIn = new(
            stores.Accounts,
            passwords.Checker,
            rules.Attempts,
            tokens,
            new PasswordRenewal(stores.Accounts, passwords.Hasher, passwords.Gate, logger),
            new SingleplayerAccounts(stores.Accounts, passwords.Checker, rules.Door, rules.LaunchSecret, rules.Time),
            rules.Doors,
            rules.Kicked,
            rules.Time);
        AccountRegistration registration = new(
            stores.Accounts, stores.Characters, passwords.Hasher, passwords.Gate, rules.Attempts.Limiter, rules.Door, rules.Doors, rules.Time);
        AccountCharacters characters = new(stores.Characters, rules.Time, content.ItemRules, content.Progression, content.Races, content.DebugKit);
        return new AccountServices(signIn, tokens, registration, characters);
    }
}
