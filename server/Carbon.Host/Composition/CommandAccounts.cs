// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence;
using Carbon.Application.Identity;
using Carbon.Application.Permissions;
using Carbon.Host.Networking;

namespace Carbon.Host.Composition;

/// <summary>Who may give a command, and what is done to an account.</summary>
internal sealed record CommandAccounts(
    RoleCommandAuthorization Authorization,
    ConnectionRoleTracker Roles,
    IAccountStore Accounts,
    IRememberTokenStore RememberTokens,
    SessionTransportRegistry Transports,
    KickedAccounts Kicked);
