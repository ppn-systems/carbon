// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Identity;

/// <summary>What happened to a sign-in or a registration.</summary>
public enum AuthenticationStatus
{
    /// <summary>The server refused for a reason with no value of its own; see <see cref="AuthenticationOutcome.Reason"/>.</summary>
    Refused = 0,

    /// <summary>The account is signed in.</summary>
    SignedIn,

    /// <summary>The account was made and is signed in.</summary>
    Registered,

    /// <summary>There is no host or port to connect to.</summary>
    InvalidEndpoint,

    /// <summary>The name or the password is missing.</summary>
    CredentialsRequired,

    /// <summary>The name has a length no account can have.</summary>
    UsernameLength,

    /// <summary>The password has a length no account can have.</summary>
    PasswordLength,

    /// <summary>The server says the password or the remember-me token is not valid.</summary>
    InvalidCredentials,

    /// <summary>An account of that name exists already.</summary>
    AccountExists,

    /// <summary>The account is locked.</summary>
    Locked,

    /// <summary>The server does not accept what was sent.</summary>
    InvalidFormat,

    /// <summary>The client and the server speak different protocol versions.</summary>
    VersionMismatch,

    /// <summary>The server is shutting down.</summary>
    ServerClosing,

    /// <summary>The local world holds as many players as it takes.</summary>
    WorldFull,

    /// <summary>No answer came.</summary>
    Unreachable,

    /// <summary>Too many requests; try again later.</summary>
    TooFast,

    /// <summary>The server refused the connection: it is busy; see <see cref="AuthenticationOutcome.RetryAfter"/>.</summary>
    ServerBusy,
}
