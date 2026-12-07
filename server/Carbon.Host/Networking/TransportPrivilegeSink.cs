// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Permissions;
using Nalix.Abstractions.Networking;

namespace Carbon.Host.Networking;

/// <summary>
/// Updates live Nalix <see cref="IConnection.Level"/> privilege tiers when a session's effective RBAC role changes
/// (ADR-065).
/// </summary>
internal sealed class TransportPrivilegeSink(SessionTransportRegistry transportRegistry) : IConnectionPrivilegeSink
{
    private readonly SessionTransportRegistry _transportRegistry =
        transportRegistry ?? throw new ArgumentNullException(nameof(transportRegistry));

    /// <inheritdoc/>
    public void ApplyRolePrivilege(ulong connectionId, CompiledRole role)
    {
        ArgumentNullException.ThrowIfNull(role);
        IConnectionHub? hub = _transportRegistry.ResolveHub();
        if (hub?.GetConnection(connectionId) is { } connection)
        {
            connection.Level = role.TransportLevel;
        }
    }
}
