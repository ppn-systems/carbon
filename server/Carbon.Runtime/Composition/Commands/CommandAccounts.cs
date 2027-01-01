// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Identity.Security;
using Carbon.Application.Permissions;
using Carbon.Runtime.Networking;

namespace Carbon.Runtime.Composition.Commands;

/// <summary>Who may give a command, and what is done to an account.</summary>
internal sealed record CommandAccounts(
    ConnectionRoleTracker Roles,
    AccountStore Accounts,
    RememberTokenStore RememberTokens,
    SessionTransportRegistry Transports,
    KickedAccounts Kicked);
