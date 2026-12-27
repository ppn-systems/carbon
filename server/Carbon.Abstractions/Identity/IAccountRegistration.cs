// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Profiles;

namespace Carbon.Abstractions.Identity;

/// <summary>Registers accounts and says whether a name is free.</summary>
public interface IAccountRegistration
{
    /// <summary>
    /// Probes whether a unified profile name is available, registered, or online without authenticating (ADR-075).
    /// </summary>
    Task<ProfileAvailability> CheckProfileStatusAsync(
        string profileName,
        ushort protocolVersion,
        string? clientAddress,
        Func<Guid, bool> isAccountOnline,
        CancellationToken ct = default);

    /// <summary>
    /// Registers a new account and hashes its password.
    /// </summary>
    Task<AuthOutcome> RegisterAsync(string username, string password, ushort protocolVersion, string? clientAddress, CancellationToken ct = default);
}
