// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Contracts.Identity.SignIn;

namespace Carbon.Application.Identity;

/// <summary>What a sign-in whose credentials held answers for the account as it is stored.</summary>
internal static class SignInOutcome
{
    public static AuthOutcome For(AccountRecord account) =>
        account.IsBanned
            ? new AuthOutcome(AuthStatus.Locked, Guid.Empty)
            : new AuthOutcome(AuthStatus.Ok, account.Id, account.RoleId, account.Username);
}
