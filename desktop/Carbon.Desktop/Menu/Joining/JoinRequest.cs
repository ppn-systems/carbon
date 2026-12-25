// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Identity;
using Nalix.Abstractions.Primitives;

namespace Carbon.Desktop.Menu.Joining;

/// <summary>
/// What <see cref="JoinState"/> asks to be done next: one thing of the server or the disk, leaving the screen, or nothing.
/// </summary>
internal abstract record JoinRequest
{
    private JoinRequest()
    {
    }

    /// <summary>Gets the request that asks for nothing.</summary>
    public static JoinRequest None { get; } = new Nothing();

    /// <summary>Nothing to do until the player or an answer says more.</summary>
    public sealed record Nothing : JoinRequest;

    /// <summary>Wait for the sign-out a screen left behind.</summary>
    public sealed record AwaitSignOut : JoinRequest;

    /// <summary>Ask the server what the name is to it.</summary>
    public sealed record Probe(GameServer Server, string Name) : JoinRequest;

    /// <summary>Sign in with a remembered token.</summary>
    public sealed record TokenSignIn(string Host, ushort Port, Bytes32 Token) : JoinRequest;

    /// <summary>Sign in with a password, or register the account with it.</summary>
    public sealed record PasswordSignIn(GameServer Server, string Name, string Password, bool Registers) : JoinRequest;

    /// <summary>Keep the sign-in that has just succeeded.</summary>
    public sealed record Remember(GameServer Server, string Name) : JoinRequest;

    /// <summary>Enter the world with the hero of the account, made under <paramref name="Name"/> if it has none.</summary>
    public sealed record EnterWorld(string Name) : JoinRequest;

    /// <summary>Write the chosen hero name to disk.</summary>
    public sealed record SaveHeroName(string Name) : JoinRequest;

    /// <summary>Delete the local copy of a token the server rejected.</summary>
    public sealed record ClearRemembered(RememberedAccount Account) : JoinRequest;

    /// <summary>Forget a remembered account the player no longer wants offered.</summary>
    public sealed record Forget(RememberedAccount Account) : JoinRequest;

    /// <summary>Forget what is remembered for the server, after a sign-in without "Remember me".</summary>
    public sealed record ForgetSignIn(GameServer Server) : JoinRequest;

    /// <summary>Sign out; nobody waits for it.</summary>
    public sealed record SignOut : JoinRequest;

    /// <summary>
    /// Go back to the server list. A sign-in is ended behind the screen if <paramref name="EndsSignIn"/>, once the
    /// running request has stopped if <paramref name="AfterRunning"/>.
    /// </summary>
    public sealed record ServerList(bool EndsSignIn, bool AfterRunning) : JoinRequest;

    /// <summary>Go into the world.</summary>
    public sealed record World : JoinRequest;
}
