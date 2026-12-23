// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Pets;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.Creatures;

/// <summary>
/// Validated creature configuration documents (<c>monsters.json</c> + <c>spawning.json</c>) loaded server-side from
/// <c>resources/config</c>. Clients never load these files.
/// </summary>
/// <param name="Catalog">Monster catalog.</param>
/// <param name="Spawning">Spawning / scaling configuration.</param>
public sealed record CreatureContent(MonsterCatalog Catalog, SpawningConfig Spawning)
{
    /// <summary>Monster catalog document file name.</summary>
    public const string MonstersFileName = "monsters.json";

    /// <summary>Spawning configuration document file name.</summary>
    public const string SpawningFileName = "spawning.json";

    /// <summary>Gets the pet rules (ADR-104); without them nothing can be tamed.</summary>
    public PetRules? Pets { get; init; }

    /// <summary>
    /// Parses both documents from JSON text.
    /// </summary>
    /// <param name="monstersJson">Content of <c>monsters.json</c>.</param>
    /// <param name="spawningJson">Content of <c>spawning.json</c>.</param>
    /// <returns>The validated content.</returns>
    public static CreatureContent FromJson(string monstersJson, string spawningJson) =>
        new(MonsterCatalog.FromJson(monstersJson), SpawningConfig.FromJson(spawningJson));

    /// <summary>
    /// Loads both documents from <paramref name="configDirectory"/>.
    /// </summary>
    /// <param name="configDirectory">Directory containing the config documents.</param>
    /// <returns>The validated content.</returns>
    public static CreatureContent LoadFromDirectory(string configDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configDirectory);
        CreatureContent content = FromJson(
            File.ReadAllText(Path.Combine(configDirectory, MonstersFileName)),
            File.ReadAllText(Path.Combine(configDirectory, SpawningFileName)));
        string pets = Path.Combine(configDirectory, PetRules.FileName);
        return File.Exists(pets) ? content with { Pets = PetRules.LoadFromJson(File.ReadAllText(pets), content.Catalog) } : content;
    }

    /// <summary>
    /// Searches <paramref name="startDirectory"/> and its ancestors for <c>config</c> (published host layout) or
    /// <c>resources/config</c> (repository layout) containing <c>monsters.json</c>.
    /// </summary>
    /// <param name="startDirectory">Directory to start from (usually <see cref="AppContext.BaseDirectory"/>).</param>
    /// <returns>The config directory, or <see langword="null"/> when none was found.</returns>
    public static string? FindConfigDirectory(string startDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(startDirectory);
        for (DirectoryInfo? dir = new(startDirectory); dir is not null; dir = dir.Parent)
        {
            string published = Path.Combine(dir.FullName, "config");
            if (File.Exists(Path.Combine(published, MonstersFileName)))
            {
                return published;
            }

            string repo = Path.Combine(dir.FullName, "resources", "config");
            if (File.Exists(Path.Combine(repo, MonstersFileName)))
            {
                return repo;
            }
        }

        return null;
    }

    /// <summary>
    /// Loads from the first <c>config</c> or <c>resources/config</c> directory containing <c>monsters.json</c>
    /// found walking up from <see cref="AppContext.BaseDirectory"/> (or <see cref="Environment.CurrentDirectory"/>).
    /// </summary>
    /// <returns>The validated content.</returns>
    /// <exception cref="DirectoryNotFoundException">Thrown when no config directory is found.</exception>
    public static CreatureContent LoadDefault()
    {
        string directory = FindConfigDirectory(AppContext.BaseDirectory)
            ?? FindConfigDirectory(Environment.CurrentDirectory)
            ?? throw new DirectoryNotFoundException(
                $"config/{MonstersFileName} or resources/config/{MonstersFileName} not found above '{AppContext.BaseDirectory}'.");
        return LoadFromDirectory(directory);
    }
}
