// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Session;
using Nalix.Abstractions.Primitives;

namespace Carbon.Desktop.Abstractions.Identity;

/// <summary>
/// Role-segregated network connection and account authentication port (ISP).
/// Consumed exclusively by authentication views and lifecycle orchestrators.
/// </summary>
public interface IAuthenticationGateway : IConnectionStatus
{
    /// <summary>Gets a value indicating whether the session has authenticated an account.</summary>
    bool IsAuthenticated { get; }

    /// <summary>Connects over encrypted TCP and probes whether <paramref name="profileName"/> is available, registered, or online (ADR-075).</summary>
    Task<ProfileStatusOutcome> CheckProfileStatusAsync(string host, ushort tcpPort, string profileName, CancellationToken ct = default);

    /// <summary>Connects over encrypted TCP (X25519 AEAD handshake) and authenticates an existing account.</summary>
    Task<AuthenticationOutcome> LoginAsync(string host, ushort tcpPort, string username, string password, CancellationToken ct = default);

    /// <summary>Connects over encrypted TCP (X25519 AEAD handshake) and registers a new account.</summary>
    Task<AuthenticationOutcome> RegisterAsync(string host, ushort tcpPort, string username, string password, CancellationToken ct = default);

    /// <summary>Connects and signs in with a remember-me token instead of a password (ADR-037).</summary>
    Task<AuthenticationOutcome> LoginWithTokenAsync(string host, ushort tcpPort, Bytes32 token, CancellationToken ct = default);

    /// <summary>Asks the server for a remember-me token for the signed-in account, or returns <see langword="null"/> when refused (ADR-037).</summary>
    Task<RememberTokenGrant?> RequestRememberTokenAsync(CancellationToken ct = default);

    /// <summary>Best-effort: connects and revokes a remember-me token on the server so it can never sign in again (ADR-037).</summary>
    Task RevokeRememberTokenAsync(string host, ushort tcpPort, Bytes32 token, CancellationToken ct = default);

    /// <summary>Leaves the active world, closes Authenticated UDP, and logs out the authenticated session.</summary>
    Task LogoutAsync(CancellationToken ct = default);

    /// <summary>Connects, authenticates, creates/selects the configured character, and enters the world.</summary>
    Task InitializeAsync(CancellationToken ct = default);
}
