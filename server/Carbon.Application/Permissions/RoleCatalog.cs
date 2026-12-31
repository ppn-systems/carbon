// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using Carbon.Abstractions.Permissions;

namespace Carbon.Application.Permissions;

/// <summary>
/// Pure immutable RBAC domain catalog holding flattened role definitions and lookups (ADR-065).
/// Compilation from JSON lives in <see cref="RoleCatalogCompiler"/>.
/// </summary>
public sealed class RoleCatalog : IRoleCatalog
{
    /// <summary>Canonical default role identifier assigned by <c>/op</c>.</summary>
    public const string DefaultOperatorRoleId = "admin";

    private readonly FrozenDictionary<string, CompiledRole> _roles;

    internal RoleCatalog(
        string defaultRoleId,
        string singleplayerCheatsRoleId,
        string operatorRoleId,
        string ownerRoleId,
        FrozenDictionary<string, CompiledRole> roles)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultRoleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(singleplayerCheatsRoleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(operatorRoleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerRoleId);
        _roles = roles ?? throw new ArgumentNullException(nameof(roles));
        this.RoleIds = [.. roles.Values.OrderBy(static r => r.Priority).ThenBy(static r => r.Id, StringComparer.Ordinal).Select(static r => r.Id)];
        this.DefaultRoleId = defaultRoleId;
        this.SingleplayerCheatsRoleId = singleplayerCheatsRoleId;
        this.OperatorRoleId = operatorRoleId;
        this.OwnerRoleId = ownerRoleId;
    }

    /// <summary>Gets the built-in fallback catalog used when <c>roles.json</c> is absent in unit tests.</summary>
    public static RoleCatalog CreateDefault() => Parse(/*lang=json,strict*/ """
        {
          "schemaVersion": 1,
          "defaultRole": "player",
          "singleplayerCheatsRole": "owner",
          "roles": {
            "player": {
              "priority": 0,
              "inherits": [],
              "permissions": ["command.help", "command.pos", "command.seed", "command.list", "command.time.query", "command.mods", "command.report"]
            },
            "moderator": {
              "priority": 10,
              "inherits": ["player"],
              "permissions": ["command.mute", "command.unmute", "command.kick", "command.say"]
            },
            "event_host": {
              "priority": 20,
              "inherits": ["player"],
              "permissions": ["command.say", "command.summon", "command.weather", "command.time.*", "command.locate"]
            },
            "gm": {
              "priority": 30,
              "inherits": ["moderator", "event_host"],
              "permissions": ["command.tp", "command.spawn", "command.zone", "command.give", "command.clear", "command.gold", "command.diamond", "command.repair", "command.enchant", "command.kill", "command.heal", "command.feed", "command.effect", "command.xp", "command.level", "command.god", "command.gamemode"]
            },
            "admin": {
              "priority": 80,
              "inherits": ["gm"],
              "permissions": ["command.ban", "command.unban", "command.role", "command.op", "command.deop", "command.reload", "command.save"]
            },
            "owner": {
              "priority": 100,
              "inherits": ["admin"],
              "permissions": ["*"]
            }
          }
        }
        """);

    /// <summary>Parses and compiles a <c>roles.json</c> document.</summary>
    public static RoleCatalog Parse(string json) => RoleCatalogCompiler.CompileFromJson(json);

    /// <inheritdoc/>
    public IReadOnlyList<string> RoleIds { get; }

    /// <inheritdoc/>
    public string DefaultRoleId { get; }

    /// <inheritdoc/>
    public string SingleplayerCheatsRoleId { get; }

    /// <inheritdoc/>
    public string OperatorRoleId { get; }

    /// <inheritdoc/>
    public string OwnerRoleId { get; }

    /// <inheritdoc/>
    public bool TryGetRole(string? roleId, out CompiledRole? role)
    {
        if (string.IsNullOrWhiteSpace(roleId))
        {
            role = null;
            return false;
        }

        return _roles.TryGetValue(roleId.Trim(), out role);
    }

    /// <inheritdoc/>
    public CompiledRole ResolveRoleOrDefault(string? roleId)
    {
        if (this.TryGetRole(roleId, out CompiledRole? found) && found is not null)
        {
            return found;
        }

        return _roles[this.DefaultRoleId];
    }
}
