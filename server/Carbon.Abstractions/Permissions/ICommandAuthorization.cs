// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Permissions;

/// <summary>
/// Thread-safe RBAC evaluator for slash commands and live session privilege resolution (ADR-065).
/// Supports atomic hot-reload via <c>/reload</c>.
/// </summary>
public interface ICommandAuthorization
{
    /// <summary>Gets the active compiled role catalog.</summary>
    IRoleCatalog CurrentCatalog { get; }

    /// <summary>Returns whether <paramref name="caller"/> is authorized to run <paramref name="permissionNode"/>.</summary>
    bool CanExecute(CommandCaller caller, string permissionNode);

    /// <summary>Resolves a compiled role for an account role identifier.</summary>
    CompiledRole ResolveRole(string? roleId);

    /// <summary>Atomically swaps the active role catalog after validation.</summary>
    void UpdateCatalog(IRoleCatalog catalog);
}
