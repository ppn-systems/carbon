// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.Commands;
using Carbon.Application.Commands.BuiltIn;
using Carbon.Application.Modding;
using Carbon.Application.World;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Configuration.Modding.Scripting.Ports;
using Carbon.Primitives.Random;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Configuration;
using Carbon.Runtime.Configuration.Reload;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Composition.Runtime;

/// <summary>
/// Composes the hot-reloadable community modding script runtime, <see cref="WorldScriptContext"/>, and domain
/// lifecycle event adapter for <c>Carbon.Host</c> (ADR-069, ADR-071).
/// </summary>
internal static class HostModdingComposition
{
    public static void LogLoadedConfigAndMods(GameConfigStore config, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(logger);
        OperatorOverlayLog.Write(config, logger);
        if (!logger.IsEnabled(LogLevel.Information))
        {
            return;
        }

        logger.LogInformation(
            "Loaded {Count} config documents from {Directory} (manifest v{Version}, mods={ModCount}).",
            config.Entries.Count,
            config.Directory,
            config.ManifestVersion,
            config.LoadedMods.Count);

        for (int i = 0; i < config.LoadedMods.Count; i++)
        {
            ModManifest mod = config.LoadedMods[i].Manifest;
            logger.LogInformation("  + Mod loaded: {ModId} v{Version} ({Name})", mod.Id, mod.Version, mod.Name);
        }
    }

    public static ServerModding Create(
        ServerContent content,
        WorldDirectory world,
        ISystemNoticeService notices,
        ICommandOutboundSink outboundSink,
        IGameplayEntropy entropy,
        ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(notices);
        ArgumentNullException.ThrowIfNull(outboundSink);
        ArgumentNullException.ThrowIfNull(logger);

        ReloadableScriptRuntime scripts = new(content.Scripts);
        IScriptContext context = new WorldScriptContext(world.Operator, notices, outboundSink, logger);
        ModScriptRolls rolls = new(entropy);
        IWorldLifecycleObserver observer = new WorldScriptObserver(scripts, context, () => world.CurrentTick, rolls);
        world.Shared.LifecycleObserver.Set(observer);

        return new ServerModding(content.Config, scripts, context, rolls, observer);
    }

    /// <summary>
    /// Binds transactional mod script + dynamic slash-command hot-reload onto <see cref="GameConfigStore.Reload"/>
    /// (ADR-071).
    /// </summary>
    public static void BindHotReload(
        GameConfigStore config,
        ServerModding modding,
        IWorldAdminService world,
        IOnlinePlayerRoster roster,
        CommandDispatcher dispatcher,
        ushort tickRate,
        ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(modding);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(roster);
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(logger);

        config.AddModReloadStep(nextMods =>
        {
            ScriptRuntime compiled = ScriptRuntime.LoadFromMods(nextMods);
            List<ISlashCommand> modCommands = new ModScriptCommands(compiled, modding.Context, modding.Rolls, world, roster, tickRate).CreateCommands();
            return () =>
            {
                modding.Scripts.Replace(compiled);
                dispatcher.ReplaceExtensionCommands(modCommands);
                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation(
                        "Mod runtime reloaded ({ModCount} mods, {RuleCount} script rules, {CommandCount} mod commands).",
                        nextMods.Count,
                        compiled.RuleCount,
                        modCommands.Count);
                }
            };
        });
    }

    public static void EmitWorldStarted(ServerModding modding, WorldDirectory world)
    {
        ArgumentNullException.ThrowIfNull(modding);
        ArgumentNullException.ThrowIfNull(world);

        if (modding.Scripts.RuleCount == 0)
        {
            return;
        }

        foreach (AuthoritativeWorld instance in world.Worlds)
        {
            WorldLifecycleEvent started = new(
                WorldLifecycleEventKind.WorldStarted,
                instance.WorldId,
                IsNight: false,
                IsBloodMoon: false);
            modding.LifecycleObserver.OnWorldEvent(in started);
        }
    }
}
