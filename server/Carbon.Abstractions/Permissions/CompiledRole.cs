// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Immutable;
using Nalix.Abstractions.Security;

namespace Carbon.Abstractions.Permissions;

/// <summary>
/// Pre-flattened RBAC role definition compiled from <c>resources/config/roles.json</c> (ADR-065).
/// Zero allocations on permission checks and Native AOT compatible.
/// </summary>
public sealed class CompiledRole
{
    /// <summary>Initializes a new instance of the <see cref="CompiledRole"/> class.</summary>
    public CompiledRole(
        string id,
        int priority,
        bool hasWildcardAll,
        FrozenSet<string> exactPermissions,
        ImmutableArray<string> wildcardPrefixes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        this.Id = id;
        this.Priority = priority;
        this.HasWildcardAll = hasWildcardAll;
        this.ExactPermissions = exactPermissions ?? throw new ArgumentNullException(nameof(exactPermissions));
        this.WildcardPrefixes = wildcardPrefixes;
    }

    /// <summary>Gets the canonical role identifier (e.g. <c>player</c>, <c>gm</c>, <c>admin</c>).</summary>
    public string Id { get; }

    /// <summary>Gets the numeric authority rank used for anti-escalation checks.</summary>
    public int Priority { get; }

    /// <summary>Gets whether this role grants <c>*</c> (all permissions).</summary>
    public bool HasWildcardAll { get; }

    /// <summary>Gets flattened exact lowercase permission nodes granted by this role and its parents.</summary>
    public FrozenSet<string> ExactPermissions { get; }

    /// <summary>Gets flattened dot-terminated wildcard prefixes (e.g. <c>"command.time."</c>).</summary>
    public ImmutableArray<string> WildcardPrefixes { get; }

    /// <summary>Gets the coarse Nalix transport permission tier mapped from <see cref="Priority"/>.</summary>
    public PermissionLevel TransportLevel => this.Priority switch
    {
        >= 100 => PermissionLevel.OWNER,
        >= 80 => PermissionLevel.SYSTEM_ADMINISTRATOR,
        >= 30 => PermissionLevel.TENANT_ADMINISTRATOR,
        >= 10 => PermissionLevel.SUPERVISOR,
        _ => PermissionLevel.USER,
    };

    /// <summary>Evaluates whether this role grants <paramref name="permissionNode"/> in O(1).</summary>
    public bool HasPermission(string permissionNode)
    {
        if (this.HasWildcardAll)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(permissionNode))
        {
            return false;
        }

        if (this.ExactPermissions.Contains(permissionNode))
        {
            return true;
        }

        for (int i = 0; i < this.WildcardPrefixes.Length; i++)
        {
            if (permissionNode.StartsWith(this.WildcardPrefixes[i], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
