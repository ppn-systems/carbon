// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>The keys of the shipped JSON files.</summary>
internal sealed class ConfigFiles
{
    private const string Folder = "resources/config/";

    private static readonly JsonDocumentOptions s_options = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    private readonly TrackedTree _tree;

    public ConfigFiles(TrackedTree tree) => _tree = tree;

    /// <summary>The shipped file of that name or path: a config first, else the one JSON resource so called.</summary>
    public string? Find(string name)
    {
        if (_tree.HasFile(name))
        {
            return name;
        }

        if (_tree.HasFile(Folder + name))
        {
            return Folder + name;
        }

        List<string> named = [.. _tree.Files.Where(f => f.StartsWith("resources/", StringComparison.Ordinal) && f.EndsWith("/" + name, StringComparison.Ordinal))];
        return named.Count == 1 ? named[0] : null;
    }

    /// <summary>Whether the dotted <paramref name="key"/> is in the file; a list is looked into item by item.</summary>
    public bool HasKey(string path, string key)
    {
        using JsonDocument document = JsonDocument.Parse(_tree.Text(path), s_options);
        return Holds(document.RootElement, key.Replace("[]", string.Empty, StringComparison.Ordinal).Split('.'), 0);
    }

    private static bool Holds(JsonElement element, string[] parts, int at)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            return element.EnumerateArray().Any(item => Holds(item, parts, at));
        }

        if (at == parts.Length)
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        // "*" and "<id>" stand for any key.
        return parts[at] == "*" || parts[at].StartsWith('<')
            ? element.EnumerateObject().Any(p => Holds(p.Value, parts, at + 1))
            : element.TryGetProperty(parts[at], out JsonElement next) && Holds(next, parts, at + 1);
    }
}
