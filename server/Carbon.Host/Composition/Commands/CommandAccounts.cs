// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Identity.Security;
using Carbon.Application.Permissions;
using Carbon.Host.Networking;

namespace Carbon.Host.Composition.Commands;

/// <summary>Who may give a command, and what is done to an account.</summary>
internal sealed record CommandAccounts(
    RoleCommandAuthorization Authorization,
    ConnectionRoleTracker Roles,
    AccountStore Accounts,
    RememberTokenStore RememberTokens,
    SessionTransportRegistry Transports,
    KickedAccounts Kicked);
