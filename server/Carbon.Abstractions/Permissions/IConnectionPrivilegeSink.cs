// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Permissions;

/// <summary>
/// Propagates compiled RBAC role changes onto live network transport connections without coupling permission services
/// directly to transport interfaces (ADR-065).
/// </summary>
public interface IConnectionPrivilegeSink
{
    /// <summary>Applies <paramref name="role"/>'s transport privilege tier to <paramref name="connectionId"/> if connected.</summary>
    void ApplyRolePrivilege(ulong connectionId, CompiledRole role);
}
