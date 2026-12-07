// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Abstractions.Permissions;

namespace Carbon.Application.Permissions;

/// <summary>
/// Native-AOT JSON compiler and flattened RBAC catalog for <c>resources/config/roles.json</c> (ADR-065).
/// </summary>
public sealed class RoleCatalog : IRoleCatalog
{
    private readonly FrozenDictionary<string, CompiledRole> _roles;

    private RoleCatalog(
        string defaultRoleId,
        string singleplayerCheatsRoleId,
        FrozenDictionary<string, CompiledRole> roles)
    {
        this.DefaultRoleId = defaultRoleId;
        this.SingleplayerCheatsRoleId = singleplayerCheatsRoleId;
        _roles = roles;
    }

    /// <summary>Gets the built-in fallback catalog used when <c>roles.json</c> is absent in unit tests.</summary>
    public static RoleCatalog CreateDefault() => Parse("""
        {
          "schemaVersion": 1,
          "defaultRole": "player",
          "singleplayerCheatsRole": "owner",
          "roles": {
            "player": {
              "priority": 0,
              "inherits": [],
              "permissions": ["command.help", "command.pos", "command.seed", "command.list", "command.time.query"]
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
              "permissions": ["command.tp", "command.spawn", "command.zone", "command.give", "command.clear", "command.gold", "command.diamond", "command.repair", "command.enchant", "command.kill", "command.heal", "command.feed", "command.effect", "command.xp", "command.level", "command.god"]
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

    /// <inheritdoc/>
    public string DefaultRoleId { get; }

    /// <inheritdoc/>
    public string SingleplayerCheatsRoleId { get; }

    /// <inheritdoc/>
    public IReadOnlyCollection<CompiledRole> Roles => _roles.Values;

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

    /// <summary>Loads <c>roles.json</c> from disk if present, otherwise returns <see cref="CreateDefault"/>.</summary>
    public static RoleCatalog LoadFromFileOrDefault(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return CreateDefault();
        }

        return Parse(File.ReadAllText(path));
    }

    /// <summary>Parses and validates a <c>roles.json</c> document without reflection.</summary>
    public static RoleCatalog Parse(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("roles.json root must be a JSON object.");
        }

        string defaultRole = ReadRequiredString(root, "defaultRole").ToLowerInvariant();
        string spCheatsRole = ReadRequiredString(root, "singleplayerCheatsRole").ToLowerInvariant();
        if (!root.TryGetProperty("roles", out JsonElement rolesElem) || rolesElem.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("roles.json must define a 'roles' object.");
        }

        Dictionary<string, RawRole> rawRoles = new(StringComparer.OrdinalIgnoreCase);
        foreach (JsonProperty prop in rolesElem.EnumerateObject())
        {
            string id = prop.Name.Trim().ToLowerInvariant();
            if (id.Length == 0 || prop.Value.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException($"Invalid role entry '{prop.Name}'.");
            }

            int priority = prop.Value.TryGetProperty("priority", out JsonElement prioElem) && prioElem.TryGetInt32(out int p)
                ? p
                : throw new InvalidDataException($"Role '{id}' must specify an integer 'priority'.");
            List<string> inherits = ReadStringArray(prop.Value, "inherits", required: false);
            List<string> perms = ReadStringArray(prop.Value, "permissions", required: true);
            rawRoles[id] = new RawRole(id, priority, inherits, perms);
        }

        if (!rawRoles.ContainsKey(defaultRole))
        {
            throw new InvalidDataException($"defaultRole '{defaultRole}' does not exist in roles.json.");
        }

        if (!rawRoles.ContainsKey(spCheatsRole))
        {
            throw new InvalidDataException($"singleplayerCheatsRole '{spCheatsRole}' does not exist in roles.json.");
        }

        Dictionary<string, CompiledRole> compiled = new(StringComparer.OrdinalIgnoreCase);
        HashSet<string> visiting = new(StringComparer.OrdinalIgnoreCase);
        foreach (string roleId in rawRoles.Keys)
        {
            _ = CompileRole(roleId, rawRoles, compiled, visiting);
        }

        return new RoleCatalog(
            defaultRole,
            spCheatsRole,
            compiled.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase));
    }

    private static CompiledRole CompileRole(
        string roleId,
        Dictionary<string, RawRole> rawRoles,
        Dictionary<string, CompiledRole> compiled,
        HashSet<string> visiting)
    {
        if (compiled.TryGetValue(roleId, out CompiledRole? ready))
        {
            return ready;
        }

        if (!rawRoles.TryGetValue(roleId, out RawRole raw))
        {
            throw new InvalidDataException($"Referenced parent role '{roleId}' does not exist in roles.json.");
        }

        if (!visiting.Add(roleId))
        {
            throw new InvalidDataException($"Cyclic role inheritance detected at '{roleId}'.");
        }

        bool hasWildcardAll = false;
        HashSet<string> exact = new(StringComparer.OrdinalIgnoreCase);
        HashSet<string> prefixSet = new(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < raw.Inherits.Count; i++)
        {
            CompiledRole parent = CompileRole(raw.Inherits[i], rawRoles, compiled, visiting);
            if (parent.HasWildcardAll)
            {
                hasWildcardAll = true;
            }

            foreach (string node in parent.ExactPermissions)
            {
                _ = exact.Add(node);
            }

            for (int j = 0; j < parent.WildcardPrefixes.Length; j++)
            {
                _ = prefixSet.Add(parent.WildcardPrefixes[j]);
            }
        }

        for (int i = 0; i < raw.Permissions.Count; i++)
        {
            string node = raw.Permissions[i].Trim().ToLowerInvariant();
            if (node.Length == 0)
            {
                continue;
            }

            if (string.Equals(node, "*", StringComparison.Ordinal))
            {
                hasWildcardAll = true;
            }
            else if (node.EndsWith(".*", StringComparison.Ordinal))
            {
                _ = prefixSet.Add(node[..^1]);
            }
            else
            {
                _ = exact.Add(node);
            }
        }

        _ = visiting.Remove(roleId);

        CompiledRole result = new(
            raw.Id,
            raw.Priority,
            hasWildcardAll,
            exact.ToFrozenSet(StringComparer.OrdinalIgnoreCase),
            [.. prefixSet]);
        compiled[raw.Id] = result;
        return result;
    }

    private static string ReadRequiredString(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out JsonElement elem) || elem.ValueKind != JsonValueKind.String)
        {
            throw new InvalidDataException($"roles.json missing string property '{name}'.");
        }

        string? value = elem.GetString();
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidDataException($"roles.json property '{name}' cannot be empty.")
            : value.Trim();
    }

    private static List<string> ReadStringArray(JsonElement parent, string name, bool required)
    {
        List<string> result = [];
        if (!parent.TryGetProperty(name, out JsonElement elem))
        {
            if (required)
            {
                throw new InvalidDataException($"roles.json role missing array '{name}'.");
            }

            return result;
        }

        if (elem.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException($"roles.json property '{name}' must be an array.");
        }

        foreach (JsonElement item in elem.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                throw new InvalidDataException($"roles.json array '{name}' must contain only strings.");
            }

            string? text = item.GetString();
            if (!string.IsNullOrWhiteSpace(text))
            {
                result.Add(text.Trim());
            }
        }

        return result;
    }

    private readonly record struct RawRole(
        string Id,
        int Priority,
        List<string> Inherits,
        List<string> Permissions);
}
