// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Nalix.Rbac.Roles;

namespace Carbon.Abstractions.Permissions;

/// <summary>
/// Built-in role slugs, default catalog factory, and <see cref="RbacCatalog"/> convenience extensions (ADR-219).
/// </summary>
public static class CarbonRoles
{
    /// <summary>Canonical highest-privilege owner role slug.</summary>
    public const string Owner = "owner";

    /// <summary>Canonical role slug assigned by <c>/op</c>.</summary>
    public const string Operator = "admin";

    /// <summary>Default role slug assigned to normal multiplayer accounts.</summary>
    public const string Default = "player";

    /// <summary>Builds the default <see cref="RbacCatalog"/> used when <c>roles.json</c> is absent in unit tests.</summary>
    public static RbacCatalog CreateDefault() => RbacCatalog.CompileFromJson(/*lang=json,strict*/ """
        {
          "defaultRole": "player",
          "roles": {
            "player": {
              "level": "USER",
              "priority": 0,
              "inherits": [],
              "permissions": ["command.help", "command.pos", "command.seed", "command.list", "command.time.query", "command.mods", "command.bounty", "command.report"]
            },
            "moderator": {
              "level": "SUPERVISOR",
              "priority": 10,
              "inherits": ["player"],
              "permissions": ["command.mute", "command.unmute", "command.kick", "command.say"]
            },
            "event_host": {
              "level": "SUPERVISOR",
              "priority": 20,
              "inherits": ["player"],
              "permissions": ["command.say", "command.summon", "command.weather", "command.time.*", "command.locate"]
            },
            "gm": {
              "level": "TENANT_ADMINISTRATOR",
              "priority": 30,
              "inherits": ["moderator", "event_host"],
              "permissions": ["command.tp", "command.spawn", "command.zone", "command.give", "command.clear", "command.gold", "command.diamond", "command.repair", "command.enchant", "command.kill", "command.heal", "command.feed", "command.effect", "command.xp", "command.level", "command.god", "command.gamemode"]
            },
            "admin": {
              "level": "SYSTEM_ADMINISTRATOR",
              "priority": 80,
              "inherits": ["gm"],
              "permissions": ["command.ban", "command.unban", "command.role", "command.op", "command.deop", "command.reload", "command.save"]
            },
            "owner": {
              "level": "OWNER",
              "priority": 100,
              "inherits": ["admin"],
              "permissions": ["*"]
            }
          }
        }
        """);

    /// <summary>Gets the configured default/fallback role slug, or <see cref="Default"/> when none is declared.</summary>
    public static string DefaultRoleSlug(this RbacCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.FallbackRoles.Length > 0 ? catalog.FallbackRoles[0] : Default;
    }

    /// <summary>Resolves <paramref name="roleSlug"/>, falling back cleanly to the catalog's default role.</summary>
    public static CompiledRole ResolveOrDefault(this RbacCatalog catalog, string? roleSlug)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (!string.IsNullOrWhiteSpace(roleSlug) && catalog.TryGetRole(roleSlug.Trim(), out CompiledRole? found) && found is not null)
        {
            return found;
        }

        string defaultSlug = catalog.DefaultRoleSlug();
        if (catalog.TryGetRole(defaultSlug, out CompiledRole? fallback) && fallback is not null)
        {
            return fallback;
        }

        return catalog.Roles.Values.OrderBy(static r => r.Priority).First();
    }

    /// <summary>Gets every role slug in <paramref name="catalog"/> ordered from lowest priority to highest.</summary>
    public static IReadOnlyList<string> OrderedRoleSlugs(this RbacCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return [.. catalog.Roles.Values
            .OrderBy(static r => r.Priority)
            .ThenBy(static r => r.Slug, StringComparer.Ordinal)
            .Select(static r => r.Slug)];
    }
}
