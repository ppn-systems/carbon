// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Networking.Connection.Auth;

/// <summary>Whether a changed password asks for a new remember-me token.</summary>
internal enum TokenRenewal : byte
{
    /// <summary>Nothing kept a token of this account.</summary>
    None,

    /// <summary>The next start signs in with a new token.</summary>
    ForNextStart,

    /// <summary>The reconnect signs in with a token, which the server has just revoked.</summary>
    ForReconnect,
}
