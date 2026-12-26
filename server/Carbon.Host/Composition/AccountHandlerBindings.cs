// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World;
using Carbon.Handlers.Configuration;
using Carbon.Handlers.Identity;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Config;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Framework.Injection;
using Nalix.Hosting;

namespace Carbon.Host.Composition;

/// <summary>Maps what a connection reaches before it is in a world: sign-in, characters and config.</summary>
internal static class AccountHandlerBindings
{
    public static INetworkApplicationBuilder Map(
        INetworkApplicationBuilder builder,
        SignInParts signIn,
        WorldDirectory world,
        CommandPorts commands,
        bool loopbackOnly,
        GameConfigStore config,
        ILogger logger)
    {
        AccountServices accounts = signIn.Accounts;
        SessionTransportRegistry transports = signIn.Transports;
        LoopbackRule loopback = new(loopbackOnly);
        static IConnectionGroupRegistry? Groups() => InstanceManager.Instance.GetExistingInstance<IConnectionGroupRegistry>();
        SignInCompletion completion = new(world, config, signIn.Roles, Groups);
        return builder
            .MapHandlers(() => new SignInHandlers(
                accounts.SignIn, accounts.Registration, world, transports, completion, loopback, signIn.Roles, commands.Dispatcher, Groups))
            .MapHandlers(() => new RememberTokenHandlers(accounts.RememberTokens, loopback))
            .MapHandlers(() => new PasswordHandlers(transports, signIn.Passwords))
            .MapHandlers(() => new ProfileStatusHandlers(accounts.Registration, world, loopback))
            .MapHandlers(() => new CharacterHandlers(
                accounts.Characters,
                world,
                transports,
                signIn.Roles,
                commands.Dispatcher,
                world,
                new SupersededSessionCloser(transports, logger).Dismiss))
            .MapHandlers(() => new ConfigHandlers(config));
    }
}
