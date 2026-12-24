// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Abstractions.Permissions;

namespace Carbon.Application.Permissions;

/// <summary>
/// Thread-safe, lock-free snapshot RBAC evaluator updated atomically on boot and <c>/reload</c> (ADR-065).
/// </summary>
public sealed class RoleCommandAuthorization : ICommandAuthorization
{
    private IRoleCatalog _catalog;

    /// <summary>Initializes a new instance of the <see cref="RoleCommandAuthorization"/> class.</summary>
    public RoleCommandAuthorization(IRoleCatalog catalog) =>
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));

    /// <inheritdoc/>
    public IRoleCatalog CurrentCatalog => Volatile.Read(ref _catalog);

    /// <inheritdoc/>
    public bool CanExecute(CommandCaller caller, string permissionNode)
    {
        ArgumentNullException.ThrowIfNull(caller);
        return caller.HasPermission(permissionNode);
    }

    /// <inheritdoc/>
    public CompiledRole ResolveRole(string? roleId) =>
        this.CurrentCatalog.ResolveRoleOrDefault(roleId);

    /// <summary>Atomically swaps the active role catalog after validation.</summary>
    public void UpdateCatalog(IRoleCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _ = Interlocked.Exchange(ref _catalog, catalog);
    }
}
