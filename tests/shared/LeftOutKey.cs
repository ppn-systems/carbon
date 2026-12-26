// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;

namespace Carbon.Testing;

/// <summary>
/// A shipped document with a key left out, and the value the settings built from it hold there. A path is
/// keys and list indexes joined by dots; a property is found by its key, whatever its case.
/// </summary>
internal static class LeftOutKey
{
    /// <summary>Gets the shipped <paramref name="fileName"/> without the key at <paramref name="path"/>, which it must have.</summary>
    public static string Without(string fileName, string path) =>
        Edited(fileName, path, (owner, key) => owner.Remove(key).Should().BeTrue("'{0}' must name a shipped key", path));

    /// <summary>Gets the shipped <paramref name="fileName"/> with an empty object at <paramref name="path"/>.</summary>
    public static string Emptied(string fileName, string path) => Edited(fileName, path, (owner, key) => owner[key] = new JsonObject());

    /// <summary>Gets the value at <paramref name="path"/> of <paramref name="settings"/>.</summary>
    public static object At(object settings, string path)
    {
        object value = settings;
        foreach (string key in path.Split('.'))
        {
            value = int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int index)
                ? ((IList)value)[index]!
                : value.GetType().GetProperty(key, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase)!.GetValue(value)!;
        }

        return value;
    }

    private static string Edited(string fileName, string path, Action<JsonObject, string> edit)
    {
        JsonNode root = JsonNode.Parse(
            File.ReadAllText(RepositoryPaths.ConfigFile(fileName)),
            documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })!;
        string[] keys = path.Split('.');
        JsonNode node = root;
        for (int i = 0; i < keys.Length - 1; i++)
        {
            node = node is JsonArray list ? list[int.Parse(keys[i], CultureInfo.InvariantCulture)]! : node[keys[i]]!;
        }

        edit(node.AsObject(), keys[^1]);
        return root.ToJsonString();
    }
}
