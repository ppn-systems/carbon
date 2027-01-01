// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Players;
using Carbon.Application.Identity.Guests;
using Carbon.Handlers.Identity;
using Carbon.Runtime.Composition.Accounts;
using NSubstitute;
using Nalix.Abstractions.Networking;

namespace Carbon.Host.Tests;

/// <summary>The identity handlers of a test, wired as the host maps them.</summary>
internal sealed class TestIdentityHandlers
{
    public TestIdentityHandlers(
        AccountServices services,
        IWorldSessionGateway world,
        ISessionTransportRegistry transports,
        IGameConfigStore config,
        Func<IConnectionGroupRegistry?> groups,
        IWorldDoor? door = null,
        IGuestSeats? seats = null,
        IConnectionRoleTracker? roles = null,
        ICommandDispatcher? commands = null,
        IWorldVisibilityService? visibility = null,
        IPasswordChangeService? passwords = null,
        Action<ulong>? superseded = null)
    {
        IWorldDoor own = door ?? WorldDoor.Public();
        IGuestSeats taken = seats ?? new GuestSeats((WorldDoor)own);
        SignInCompletion completion = new(world, config, roles, taken, transports, groups);
        this.SignIn = new SignInHandlers(services.SignIn, services.Registration, world, transports, completion, own, taken, roles, commands, groups);
        this.RememberTokens = new RememberTokenHandlers(services.RememberTokens);
        this.Passwords = new PasswordHandlers(transports, passwords);
        this.ProfileStatus = new ProfileStatusHandlers(services.Registration, world, own);
        this.Characters = new CharacterHandlers(
            services.Characters,
            world,
            transports,
            roles,
            commands,
            visibility ?? Substitute.For<IWorldVisibilityService>(),
            superseded ?? (static _ => { }));
    }

    public SignInHandlers SignIn { get; }

    public RememberTokenHandlers RememberTokens { get; }

    public PasswordHandlers Passwords { get; }

    public ProfileStatusHandlers ProfileStatus { get; }

    public CharacterHandlers Characters { get; }
}
