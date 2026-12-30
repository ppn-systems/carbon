// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Economy;
using Carbon.Economy.Rules;
using Carbon.Host.Composition.Accounts;
using Carbon.Host.Composition.Modules;
using Carbon.Host.Configuration;
using Carbon.Host.Launch;
using Carbon.Host.Launch.Settings;
using Carbon.Host.Lifecycle;
using Carbon.Progression.Achievements;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Composition.Steps;

/// <summary>Reads every config document the server runs with, so that a file it does not accept stops the start here.</summary>
internal static class ContentStep
{
    /// <summary>
    /// Config documents the server uses but never sends to clients: drop rates, Lucky Wheel roll weights, price tunables,
    /// and spawn rules are server decisions a client has no reason to see.
    /// </summary>
    internal static readonly string[] ServerOnlyDocuments = ["chat", "economy", "farming_odds", "fishing", "loot", "lucky_wheel_odds", "mines", "outposts", "pets", "props", "rift", "roles", "seasons", "spawning", "tower", "traders", "treasure", "village_chests", "weather", "world_boss"];

    /// <summary>Documents that are the operator's own: a mod cannot overlay them.</summary>
    internal static readonly string[] OperatorDocuments = ["roles"];

    /// <summary>Reads the content.</summary>
    /// <exception cref="RefusedStartException">A folder is missing or a document is refused.</exception>
    public static HostContent Load(ServerLaunch launch, ILogger logger)
    {
        try
        {
            // Gameplay config is server-authoritative (ADR-014): the server builds its domains from the same snapshot it
            // serves to clients, so both sides always run on identical bytes. Community mods (ADR-069) overlay cleanly on top.
            string configDir = ResolveConfigDirectory(launch.Content.ConfigDirectory);
            string? modsDir = ModDirectoryLocator.Resolve(launch.Content.ModsDirectory, configDir);
            GameConfigStore config = GameConfigStore.Load(
                configDir,
                ServerOnlyDocuments,
                modsDir,
                operatorDocuments: OperatorDocuments,
                rewrite: RewriteOf(launch.Singleplayer, configDir));
            HostModdingComposition.LogLoadedConfigAndMods(config, logger);

            ServerGameConfig game = ServerGameConfig.Load(config.Catalog);
            DebugContentCheck.Apply(launch.Debug, game.StatusEffects, game.Economy.ItemRules);
            return new HostContent
            {
                Config = config,
                Game = game,
                Structures = ServerGameConfig.LoadStructures(config.Catalog),
                Worlds = WorldTemplateCatalogLoader.Load(config.Catalog),
                ChatRules = ChatRulesLoader.Load(config.Catalog),
                Roles = RoleCatalogLoader.Load(config.Catalog),
                Achievements = LoadAchievements(config.Catalog),
                Scripts = ScriptRuntime.LoadFromMods(config.LoadedMods),
            };
        }
        catch (InvalidDataException refused)
        {
            string? file = RefusedConfigFile.NameIn(refused);
            throw new RefusedStartException(
                file is null || refused.Message.Contains(file, StringComparison.Ordinal) ? refused.Message : $"{file}: {refused.Message}",
                refused);
        }
        catch (RefusedSettingException refused)
        {
            throw new RefusedStartException(refused.Message, refused);
        }
    }

    // A server leaves out what only singleplayer has; a singleplayer world applies its own rules (ADR-202 D2).
    private static Action<IDictionary<string, byte[]>>? RewriteOf(SingleplayerSettings? singleplayer, string configDir)
    {
        if (singleplayer is null)
        {
            return documents => SingleplayerOnlyEntries.OmitFrom(documents, configDir);
        }

        WorldRules rules = singleplayer.Rules;
        return rules == WorldRules.Standard ? null : documents => RuledDocuments.Apply(rules, documents);
    }

    private static AchievementCatalog LoadAchievements(ConfigCatalog catalog) =>
        catalog.TryGet(AchievementCatalog.DocumentName, out ConfigCatalogEntry? entry)
            ? ConfigDocuments.Read(AchievementCatalog.DocumentName + ".json", () => AchievementCatalog.LoadFromJson(Encoding.UTF8.GetString(entry.Utf8.Span)))
            : AchievementCatalog.LoadEmbedded();

    /// <summary>
    /// Returns <paramref name="configured"/> when set; otherwise the <c>resources/config</c> (or a <c>config</c> folder copied
    /// next to the binaries) found from the executable directory, then from the working directory.
    /// </summary>
    private static string ResolveConfigDirectory(string configured) =>
        configured.Length > 0
            ? configured
            : GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)
                ?? GameEconomy.FindConfigDirectory(Environment.CurrentDirectory)
                ?? throw new RefusedSettingException("resources/config was not found; set CARBON_CONFIG_DIR.");
}
