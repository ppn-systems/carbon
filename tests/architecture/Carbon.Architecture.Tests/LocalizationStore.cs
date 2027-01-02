// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Localization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Carbon.Configuration.Ini;

namespace Carbon.Architecture.Tests;

/// <summary>A string literal found in production C# source.</summary>
/// <param name="Path">Repo-relative file path.</param>
/// <param name="Line">1-based line.</param>
/// <param name="Text">Literal value (interpolations rendered as <c>{}</c>).</param>
/// <param name="Node">The literal or interpolated-string syntax node.</param>
internal sealed record SourceLiteral(string Path, int Line, string Text, SyntaxNode Node);

/// <summary>Reads <c>resources/localization</c> (INI) and scans production code for localization keys (ADR-023 D7).</summary>
internal static partial class LocalizationStore
{
    /// <summary>Key namespaces reserved for client text even before a key exists in <c>en.ini</c>.</summary>
    private static readonly string[] s_reservedNamespaces =
    [
        "biome", "building", "character", "crafting", "error", "forge", "hud", "inventory", "item", "item_set", "login",
        "menu", "monster", "notice", "npc", "settings", "skill", "stat", "structure", "toast", "tooltip", "ui", "vendor",
    ];

    /// <summary>Trailing segments that make a dotted literal a file name rather than a key.</summary>
    private static readonly HashSet<string> s_fileExtensions = new(StringComparer.Ordinal)
    {
        "json", "ini", "png", "ttf", "cfg", "txt", "bmp", "md", "cs", "glsl", "frag", "vert", "csproj", "slnx",
    };

    private static readonly Lazy<LocaleManifest> s_manifest = new(LoadManifest);
    private static readonly Lazy<IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> s_tables = new(LoadTables);
    private static readonly Lazy<IReadOnlyList<SourceLiteral>> s_codeLiterals = new(ScanCodeLiterals);

    public static string LocalizationDirectory => Path.Combine(RepositoryLayout.Root, "resources", "localization");

    public static string FontsDirectory => Path.Combine(RepositoryLayout.Root, "resources", "fonts");

    public static LocaleManifest Manifest => s_manifest.Value;

    /// <summary>Locale code → key → value.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Tables => s_tables.Value;

    public static IReadOnlyDictionary<string, string> English => Tables[LocaleCatalog.FallbackLocale];

    /// <summary>Every string literal in app/, desktop/, graphics/ and server/ production code.</summary>
    public static IReadOnlyList<SourceLiteral> CodeLiterals => s_codeLiterals.Value;

    public static bool IsWellFormedKey(string key) => KeyPattern().IsMatch(key);

    /// <summary>Returns whether a code literal looks like a localization key that must exist in <c>en.ini</c>.</summary>
    public static bool LooksLikeKeyReference(string text)
    {
        if (!IsWellFormedKey(text))
        {
            return false;
        }

        string[] segments = text.Split('.');
        if (s_fileExtensions.Contains(segments[^1]))
        {
            return false;
        }

        string ns = segments[0];
        return s_reservedNamespaces.Contains(ns, StringComparer.Ordinal) || English.Keys.Any(k => k.StartsWith(ns + ".", StringComparison.Ordinal));
    }

    /// <summary>Key literals referenced from production code, with their locations.</summary>
    public static IReadOnlyList<SourceLiteral> KeyReferences() => [.. CodeLiterals.Where(l => LooksLikeKeyReference(l.Text))];

    /// <summary>Keys derived from stable config ids and <c>BiomeKind</c> / <c>StructureKind</c> names (ADR-023 D4).</summary>
    public static IReadOnlySet<string> DerivedKeys()
    {
        HashSet<string> keys = new(StringComparer.Ordinal);
        string config = Path.Combine(RepositoryLayout.Root, "resources", "config");

        using (JsonDocument items = JsonDocument.Parse(File.ReadAllText(Path.Combine(config, "items.json"))))
        {
            foreach (JsonElement item in items.RootElement.GetProperty("items").EnumerateArray())
            {
                string code = item.GetProperty("code").GetString()!;
                keys.Add($"item.{code}.name");
                keys.Add($"item.{code}.hint");
            }
        }

        using (JsonDocument monsters = JsonDocument.Parse(File.ReadAllText(Path.Combine(config, "monsters.json"))))
        {
            foreach (JsonElement monster in monsters.RootElement.GetProperty("monsters").EnumerateArray())
            {
                string id = monster.GetProperty("id").GetString()!;
                keys.Add($"monster.{id}.name");
                keys.Add($"monster.{id}.kind");
            }
        }

        // quests.json (ADR-107): every quest has a title, a goal line and its dialogue, and every chapter a name.
        using (JsonDocument quests = JsonDocument.Parse(File.ReadAllText(Path.Combine(config, "quests.json"))))
        {
            foreach (JsonElement quest in quests.RootElement.GetProperty("quests").EnumerateArray())
            {
                string id = quest.GetProperty("id").GetString()!;
                keys.Add($"quest.{id}.title");
                keys.Add($"quest.{id}.goal");
                keys.Add($"quest.{id}.text");

                // ADR-201: a world boss quest has words of its own for a world where a horn calls the boss.
                if (quest.GetProperty("kind").GetString() == "WorldBoss")
                {
                    keys.Add($"quest.{id}.goal_horn");
                    keys.Add($"quest.{id}.text_horn");
                }

                keys.Add($"quest.chapter.{quest.GetProperty("chapter").GetInt32()}");
            }

            AddStoryKeys(keys, quests.RootElement.GetProperty("quests"));
        }

        using (JsonDocument statusEffects = JsonDocument.Parse(File.ReadAllText(Path.Combine(config, "status_effects.json"))))
        {
            foreach (JsonElement effect in statusEffects.RootElement.GetProperty("effects").EnumerateArray())
            {
                string key = effect.GetProperty("key").GetString()!;
                keys.Add($"status_effects.{key}.name");
                keys.Add($"status_effects.{key}.desc");
            }
        }

        // achievements.json (ADR-108): every achievement, the title it grants and what it counts.
        using (JsonDocument achievements = JsonDocument.Parse(File.ReadAllText(Path.Combine(config, "achievements.json"))))
        {
            foreach (JsonElement achievement in achievements.RootElement.GetProperty("achievements").EnumerateArray())
            {
                keys.Add($"achievement.{achievement.GetProperty("id").GetString()}");
                string counter = achievement.GetProperty("counter").GetString()!;
                keys.Add("achievement.counter." + string.Concat(counter.Select(static (c, i) => char.IsUpper(c) && i > 0 ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString())));
                if (achievement.TryGetProperty("title", out JsonElement title))
                {
                    keys.Add($"title.{title.GetString()}");
                }
            }
        }

        // item_sets.json (ADR-087): every set has a name.
        using (JsonDocument itemSets = JsonDocument.Parse(File.ReadAllText(Path.Combine(config, "item_sets.json"))))
        {
            foreach (JsonElement set in itemSets.RootElement.GetProperty("sets").EnumerateArray())
            {
                keys.Add($"item_set.{set.GetProperty("id").GetString()}");
            }
        }

        // enchantments.json (ADR-052): every enchant has a name, and every effect it uses an effect template.
        using (JsonDocument enchantments = JsonDocument.Parse(File.ReadAllText(Path.Combine(config, "enchantments.json"))))
        {
            foreach (JsonElement enchant in enchantments.RootElement.GetProperty("enchants").EnumerateArray())
            {
                keys.Add($"enchant.{enchant.GetProperty("id").GetString()}.name");
                string effect = enchant.GetProperty("effect").GetString()!;
                keys.Add("enchanting.effect." + string.Concat(effect.Select(static (c, i) => char.IsUpper(c) && i > 0 ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString())));
            }
        }

        // races.json names every label it shows (ADR-042): races, body types, options and their choices.
        using (JsonDocument races = JsonDocument.Parse(File.ReadAllText(Path.Combine(config, "races.json"))))
        {
            foreach (JsonElement race in races.RootElement.GetProperty("races").EnumerateArray())
            {
                keys.Add(race.GetProperty("nameKey").GetString()!);
                foreach (JsonElement body in race.GetProperty("bodies").EnumerateArray())
                {
                    keys.Add(body.GetProperty("nameKey").GetString()!);
                }

                foreach (JsonElement option in race.GetProperty("options").EnumerateArray())
                {
                    keys.Add(option.GetProperty("nameKey").GetString()!);
                    foreach (JsonElement choice in option.GetProperty("choices").EnumerateArray())
                    {
                        keys.Add(choice.GetProperty("nameKey").GetString()!);
                    }
                }
            }
        }

        // The names of villages (ADR-152): the land and a number build the key.
        foreach (Carbon.Maps.Settlements.VillageStyle style in Enum.GetValues<Carbon.Maps.Settlements.VillageStyle>())
        {
            for (int number = 0; number < Carbon.Maps.Landmarks.VillageNaming.Count; number++)
            {
                keys.Add(VillageNames.Key(style, number));
            }
        }

        foreach (Carbon.Maps.Biomes.BiomeKind biome in Enum.GetValues<Carbon.Maps.Biomes.BiomeKind>())
        {
            keys.Add(GameText.BiomeKey(biome));
            keys.Add($"codex_biome.{GameText.ToSnakeCase(biome.ToString())}");
        }

        // Every place of the codex, by the id of its row, has all its words (prompt 452).
        foreach (string id in CodexPlaceIds())
        {
            foreach (string part in (string[])["name", "about", "where", "do", "get", "beware"])
            {
                keys.Add($"codex_place.{id}.{part}");
            }
        }

        foreach (Carbon.Progression.Skills.SkillDefinition skill in Carbon.Progression.Skills.SkillCatalog.Skills.All)
        {
            keys.Add($"skill.{skill.Code}.name");
            keys.Add($"skill.{skill.Code}.summary");
        }

        using (JsonDocument progression = JsonDocument.Parse(File.ReadAllText(Path.Combine(config, "progression.json"))))
        {
            if (progression.RootElement.TryGetProperty("powerRealms", out JsonElement realms) &&
                realms.TryGetProperty("tiers", out JsonElement tiers))
            {
                foreach (JsonElement tier in tiers.EnumerateArray())
                {
                    keys.Add($"power_realm.{tier.GetProperty("code").GetString()}.name");
                }
            }
        }

        // Every NPC archetype the client can be sent (GetSpec falls back to the first one for unknown ids).
        for (int id = 0; id <= ushort.MaxValue; id++)
        {
            string name = EntityNameKeys.NpcKey(Carbon.Progression.Actors.NpcCatalog.Embedded.GetSpec((ushort)id).Name);
            keys.Add(name);
            keys.Add(name[..^".name".Length] + ".kind");
        }

        foreach (Carbon.Contracts.Maps.Building.StructureKind structure in Enum.GetValues<Carbon.Contracts.Maps.Building.StructureKind>())
        {
            if (structure != Carbon.Contracts.Maps.Building.StructureKind.None)
            {
                keys.Add(GameText.StructureKey(structure));
            }
        }

        return keys;
    }

    /// <summary>
    /// ADR-223: the words of the story that <c>quests.json</c> leads to. A choice must have its question and options. The
    /// other parts of a letter, the pages of a scene and the forms for an answer already given count only where written.
    /// </summary>
    private static void AddStoryKeys(HashSet<string> keys, JsonElement quests)
    {
        string[] choices = [.. quests.EnumerateArray()
            .Where(static q => q.TryGetProperty("choice", out _))
            .Select(static q => q.GetProperty("choice").GetString()!)];
        string[] forms = [string.Empty, .. choices.SelectMany(static c => new[] { $".{c}_1", $".{c}_2" })];

        bool AddWritten(string key)
        {
            string[] written = [.. forms.Select(form => key + form).Where(English.ContainsKey)];
            keys.UnionWith(written);
            return written.Length > 0;
        }

        // The scene that opens the story and the one that ends it are named by the client, not by a quest.
        HashSet<string> scenes = new(StringComparer.Ordinal) { "awakening", "ending" };
        foreach (JsonElement quest in quests.EnumerateArray())
        {
            string id = quest.GetProperty("id").GetString()!;
            foreach (string part in (string[])["text", "waiting", "done", "hint"])
            {
                _ = AddWritten($"quest.{id}.{part}");
                if (quest.GetProperty("kind").GetString() == "WorldBoss")
                {
                    _ = AddWritten($"quest.{id}.{part}_horn");
                }
            }

            if (quest.TryGetProperty("scene", out JsonElement scene))
            {
                _ = scenes.Add(scene.GetString()!);
            }
        }

        foreach (string choice in choices)
        {
            foreach (string part in (string[])["ask", "1", "1.leads", "2", "2.leads"])
            {
                keys.Add($"quest.choice.{choice}.{part}");
                _ = AddWritten($"quest.choice.{choice}.{part}");
            }
        }

        foreach (string scene in scenes)
        {
            // Pages are read from 1 until a number has no words, so a page after a gap stays unused.
            for (int page = 1; AddWritten($"scene.{scene}.{page}.text") | AddWritten($"scene.{scene}.{page}.speaker"); page++)
            {
            }
        }
    }

    /// <summary>Returns the base key of a plural form (<c>a.b.one</c> → <c>a.b</c>), or <see langword="null"/>.</summary>
    public static string? PluralBase(string key)
    {
        if (key.EndsWith("." + PluralRules.One, StringComparison.Ordinal))
        {
            return key[..^(PluralRules.One.Length + 1)];
        }

        return key.EndsWith("." + PluralRules.Other, StringComparison.Ordinal) ? key[..^(PluralRules.Other.Length + 1)] : null;
    }

    /// <summary>
    /// Parses every C# file under <paramref name="relativeDirectories"/> (excluding build output). A folder with none
    /// fails, <c>wasm/</c> apart, which holds no code yet.
    /// </summary>
    public static IEnumerable<(string Path, SyntaxTree Tree)> ParseSources(params string[] relativeDirectories)
    {
        foreach (string relative in relativeDirectories)
        {
            string absolute = Path.Combine(RepositoryLayout.Root, relative);
            bool found = false;
            foreach (string file in Directory.Exists(absolute)
                ? Directory.EnumerateFiles(absolute, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
                : Enumerable.Empty<string>())
            {
                string repoPath = RepositoryLayout.Relative(file);
                if (repoPath.Contains("/obj/", StringComparison.Ordinal) || repoPath.Contains("/bin/", StringComparison.Ordinal))
                {
                    continue;
                }

                found = true;
                yield return (repoPath, CSharpSyntaxTree.ParseText(File.ReadAllText(file), path: repoPath));
            }

            if (!found && relative != "wasm")
            {
                throw new InvalidOperationException($"the scan found no source file under '{relative}'");
            }
        }
    }

    /// <summary>Extracts string literals and interpolated strings from a syntax tree.</summary>
    public static IEnumerable<SourceLiteral> Literals(string path, SyntaxTree tree)
    {
        SyntaxNode root = tree.GetRoot();
        foreach (SyntaxNode node in root.DescendantNodes())
        {
            if (node is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression))
            {
                yield return new SourceLiteral(path, LineOf(node), literal.Token.ValueText, node);
            }
            else if (node is InterpolatedStringExpressionSyntax interpolated)
            {
                string text = string.Concat(interpolated.Contents.Select(static c => c is InterpolatedStringTextSyntax t ? t.TextToken.ValueText : "{}"));
                yield return new SourceLiteral(path, LineOf(node), text, node);
            }
        }
    }

    private static int LineOf(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

    // The rows of the codex's table name their place first; the only other words in it name numbers, as `new TextArg(...)`.
    private static IEnumerable<string> CodexPlaceIds() => CodeLiterals
        .Where(static l => l.Path.Replace('\\', '/').EndsWith("Codex/Places/CodexPlaces.cs", StringComparison.Ordinal))
        .Where(static l => l.Node.Parent is ArgumentSyntax { Parent.Parent: not ObjectCreationExpressionSyntax })
        .Select(static l => l.Text);

    private static IReadOnlyList<SourceLiteral> ScanCodeLiterals() =>
        [.. ParseSources("app", "desktop", "graphics", "server").SelectMany(static s => Literals(s.Path, s.Tree))];

    private static LocaleManifest LoadManifest() =>
        LocaleManifest.FromIni(IniDocument.Load(Path.Combine(LocalizationDirectory, LocaleCatalog.ManifestFileName)));

    /// <summary>Loads each locale table with the production INI parser, which rejects duplicates and malformed lines.</summary>
    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> LoadTables()
    {
        Dictionary<string, IReadOnlyDictionary<string, string>> tables = new(StringComparer.Ordinal);
        foreach (LocaleInfo locale in Manifest.Locales)
        {
            tables[locale.Code] = LocaleCatalog.LoadTable(Path.Combine(LocalizationDirectory, locale.Code + LocaleCatalog.TableExtension));
        }

        return tables;
    }

    [GeneratedRegex(@"^[a-z][a-z0-9_]*(\.[a-z0-9_]+)+$")]
    private static partial Regex KeyPattern();
}
