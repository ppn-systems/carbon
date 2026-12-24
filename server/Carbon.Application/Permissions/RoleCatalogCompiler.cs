// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Abstractions.Permissions;

namespace Carbon.Application.Permissions;

/// <summary>
/// Native-AOT JSON compiler and inheritance validator building <see cref="RoleCatalog"/> from <c>roles.json</c> (ADR-065).
/// </summary>
public static class RoleCatalogCompiler
{
    // The width of accounts.role_id on PostgreSQL; SQLite does not enforce one, so the limit is applied here.
    private const int MaxRoleIdLength = 32;

    /// <summary>Parses, validates, and flattens a <c>roles.json</c> document without reflection.</summary>
    public static RoleCatalog CompileFromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("roles.json root must be a JSON object.");
        }

        if (!root.TryGetProperty("schemaVersion", out JsonElement schemaElem) ||
            !schemaElem.TryGetInt32(out int schemaVersion) ||
            schemaVersion != 1)
        {
            throw new InvalidDataException("roles.json must declare integer schemaVersion == 1.");
        }

        string defaultRole = ReadRequiredString(root, "defaultRole").ToLowerInvariant();
        string spCheatsRole = ReadRequiredString(root, "singleplayerCheatsRole").ToLowerInvariant();
        string operatorRole = ReadOptionalString(root, "operatorRole")?.ToLowerInvariant() ?? RoleCatalog.DefaultOperatorRoleId;
        string ownerRole = ReadOptionalString(root, "ownerRole")?.ToLowerInvariant() ?? spCheatsRole;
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

            if (id.Length > MaxRoleIdLength)
            {
                throw new InvalidDataException($"Role id '{id}' is longer than {MaxRoleIdLength} characters.");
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
            rawRoles.ContainsKey(operatorRole) ? operatorRole : spCheatsRole,
            rawRoles.ContainsKey(ownerRole) ? ownerRole : spCheatsRole,
            compiled.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase));
    }

    private static string? ReadOptionalString(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out JsonElement elem) || elem.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        string? value = elem.GetString();
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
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
