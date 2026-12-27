// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Carbon.Desktop.Abstractions.Chat;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>The slash commands a player can type: of the client, of the server and of the example mods.</summary>
internal static class RegisteredCommands
{
    public static IReadOnlySet<string> Read(TrackedTree tree)
    {
        HashSet<string> verbs = new(LocalChatCommandCatalog.All.Select(static c => c.Verb), StringComparer.Ordinal);
        foreach (string file in tree.Files.Where(static f => f.StartsWith("server/", StringComparison.Ordinal) && f.EndsWith(".cs", StringComparison.Ordinal)))
        {
            string text = tree.Text(file);
            if (text.Contains("new BuiltInSlashCommand(", StringComparison.Ordinal))
            {
                verbs.UnionWith(Built(text));
            }
        }

        foreach (string file in tree.Files.Where(static f => f.StartsWith("examples/", StringComparison.Ordinal) && f.EndsWith(".script.json", StringComparison.Ordinal)))
        {
            using JsonDocument script = JsonDocument.Parse(tree.Text(file));
            Collect(script.RootElement, verbs);
        }

        return verbs;
    }

    // The name is the second argument of the constructor, the other verbs are its "aliases".
    private static IEnumerable<string> Built(string source) => CSharpSyntaxTree.ParseText(source).GetRoot()
        .DescendantNodes()
        .OfType<ObjectCreationExpressionSyntax>()
        .Where(static c => c.Type.ToString() == "BuiltInSlashCommand" && c.ArgumentList is not null)
        .SelectMany(static c => c.ArgumentList!.Arguments
            .Where((a, i) => i == 1 || a.NameColon?.Name.Identifier.Text == "aliases")
            .SelectMany(static a => a.DescendantNodesAndSelf().OfType<LiteralExpressionSyntax>())
            .Select(static l => l.Token.ValueText));

    private static void Collect(JsonElement element, HashSet<string> verbs)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                Collect(item, verbs);
            }
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (property.Name == "command" && property.Value.ValueKind == JsonValueKind.String)
                {
                    verbs.Add(property.Value.GetString()!.TrimStart('/'));
                }
                else
                {
                    Collect(property.Value, verbs);
                }
            }
        }
    }
}
