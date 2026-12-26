// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Handlers.Identity;
using Nalix.Abstractions.Networking;

namespace Carbon.Host.Tests;

/// <summary>The identity handlers of a test over the account services of <see cref="TestAccounts"/>.</summary>
internal sealed class TestIdentityHandlers
{
    private readonly IdentityHandlers _handlers;

    public TestIdentityHandlers(
        TestAccounts accounts,
        IWorldSessionGateway world,
        ISessionTransportRegistry transports,
        IGameConfigStore config,
        Func<IConnectionGroupRegistry?> groups,
        bool loopbackOnly = false,
        IConnectionRoleTracker? roles = null,
        ICommandDispatcher? commands = null,
        IWorldVisibilityService? visibility = null,
        IPasswordChangeService? passwords = null,
        Action<ulong>? superseded = null)
    {
        _handlers = new IdentityHandlers(
            accounts.SignIn, world, transports, config, groups, loopbackOnly, roles, commands, visibility, passwords, superseded);
    }

    public IdentityHandlers SignIn => _handlers;

    public IdentityHandlers RememberTokens => _handlers;

    public IdentityHandlers Passwords => _handlers;

    public IdentityHandlers ProfileStatus => _handlers;

    public IdentityHandlers Characters => _handlers;
}
