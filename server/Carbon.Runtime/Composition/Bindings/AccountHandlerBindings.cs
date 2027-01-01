// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World;
using Carbon.Handlers.Identity;
using Carbon.Handlers.Session;
using Carbon.Runtime.Composition.Accounts;
using Carbon.Runtime.Composition.Commands;
using Carbon.Runtime.Configuration;
using Carbon.Runtime.Networking;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Framework.Injection;
using Nalix.Hosting;

namespace Carbon.Runtime.Composition.Bindings;

/// <summary>Maps what a connection reaches before it is in a world: sign-in, characters and config.</summary>
internal static class AccountHandlerBindings
{
    public static INetworkApplicationBuilder Map(
        INetworkApplicationBuilder builder,
        SignInParts signIn,
        WorldDirectory world,
        CommandPorts commands,
        GameConfigStore config,
        ILogger logger)
    {
        AccountServices accounts = signIn.Accounts;
        SessionTransportRegistry transports = signIn.Transports;
        static IConnectionGroupRegistry? Groups() => InstanceManager.Instance.GetExistingInstance<IConnectionGroupRegistry>();
        SignInCompletion completion = new(world, config, signIn.Roles, signIn.Seats, transports, Groups);
        return builder
            .MapHandlers(() => new SignInHandlers(
                accounts.SignIn, accounts.Registration, world, transports, completion, signIn.Door, signIn.Seats, signIn.Roles, commands.Dispatcher, Groups))
            .MapHandlers(() => new RememberTokenHandlers(accounts.RememberTokens))
            .MapHandlers(() => new PasswordHandlers(transports, signIn.Passwords))
            .MapHandlers(() => new ProfileStatusHandlers(accounts.Registration, world, signIn.Door))
            .MapHandlers(() => new CharacterHandlers(
                accounts.Characters,
                world,
                transports,
                signIn.Roles,
                commands.Dispatcher,
                world,
                new SessionCloser(transports, logger).Dismiss))
            .MapHandlers(() => new ConfigHandlers(config));
    }
}
