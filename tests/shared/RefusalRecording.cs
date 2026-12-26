// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using FluentAssertions;

namespace Carbon.Testing;

/// <summary>
/// A recording of how a rule document is refused. Each line of the recording is
/// <c>edit ;; edit =&gt; outcome</c>: the edits spoil one copy of the shipped document, and the outcome is
/// <c>accepted</c> or the type and whole message of what the loader throws.
/// </summary>
internal static class RefusalRecording
{
    private const string Arrow = " => ";
    private const string Separator = " ;; ";

    /// <summary>Replays every line of the recording at <paramref name="recording"/> (relative to the repository root).</summary>
    public static void Verify(string recording, string shipped, Action<string> load)
    {
        List<string> expected = [];
        List<string> actual = [];
        foreach (string line in File.ReadAllLines(Path.Combine(RepositoryPaths.Root, recording)))
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            int arrow = line.LastIndexOf(Arrow, StringComparison.Ordinal);
            arrow.Should().BePositive("'{0}' of {1} needs an outcome", line, recording);
            string edits = line[..arrow];
            expected.Add(line);
            actual.Add(edits + Arrow + Outcome(Spoil(shipped, edits), load));
        }

        expected.Should().NotBeEmpty();
        actual.Should().Equal(expected);
    }

    private static string Outcome(string document, Action<string> load)
    {
        try
        {
            load(document);
            return "accepted";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return $"{ex.GetType().Name}: {ex.Message.ReplaceLineEndings("\\n")}";
        }
    }

    private static string Spoil(string shipped, string edits)
    {
        if (edits.StartsWith('!'))
        {
            return edits[1..];
        }

        JsonNode root = JsonNode.Parse(shipped)!;
        foreach (string edit in edits.Split(Separator))
        {
            Apply(root, edit);
        }

        return root.ToJsonString();
    }

    private static void Apply(JsonNode root, string edit)
    {
        if (edit.EndsWith(" -", StringComparison.Ordinal))
        {
            (JsonNode parent, string key) = Locate(root, edit[..^2]);
            if (parent is JsonArray array)
            {
                array.RemoveAt(int.Parse(key, System.Globalization.CultureInfo.InvariantCulture));
            }
            else
            {
                parent.AsObject().Remove(key).Should().BeTrue("'{0}' must name a key", edit);
            }

            return;
        }

        int append = edit.IndexOf(" += ", StringComparison.Ordinal);
        if (append >= 0)
        {
            (JsonNode parent, string key) = Locate(root, edit[..append]);
            Child(parent, key)!.AsArray().Add(Value(root, edit[(append + 4)..]));
            return;
        }

        int set = edit.IndexOf(" = ", StringComparison.Ordinal);
        set.Should().BePositive("'{0}' is no edit", edit);
        (JsonNode owner, string name) = Locate(root, edit[..set]);
        if (owner is JsonArray list)
        {
            list[int.Parse(name, System.Globalization.CultureInfo.InvariantCulture)] = Value(root, edit[(set + 3)..]);
        }
        else
        {
            owner[name] = Value(root, edit[(set + 3)..]);
        }
    }

    // "@path" is a copy of what stands there; everything else is JSON.
    private static JsonNode? Value(JsonNode root, string text)
    {
        if (!text.StartsWith('@'))
        {
            return JsonNode.Parse(text);
        }

        (JsonNode parent, string key) = Locate(root, text[1..]);
        return Child(parent, key)!.DeepClone();
    }

    private static (JsonNode Parent, string Key) Locate(JsonNode root, string path)
    {
        string[] keys = path.Replace("]", string.Empty, StringComparison.Ordinal).Split('.', '[');
        JsonNode node = root;
        for (int i = 0; i < keys.Length - 1; i++)
        {
            node = Child(node, keys[i]) ?? throw new InvalidOperationException($"'{path}' leads nowhere.");
        }

        return (node, keys[^1]);
    }

    private static JsonNode? Child(JsonNode node, string key) =>
        node is JsonArray array ? array[int.Parse(key, System.Globalization.CultureInfo.InvariantCulture)] : node[key];
}
