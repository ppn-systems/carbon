// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Application.Chat;
using Carbon.Application.Modding;
using Carbon.Application.World;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Config;
using Microsoft.Extensions.Logging;
using Carbon.Configuration.Modding.Scripting.Ports;

namespace Carbon.Host.Composition;

/// <summary>
/// Composes the community modding script runtime, <see cref="WorldScriptContext"/>, and domain lifecycle
/// event adapter for <c>Carbon.Host</c> (ADR-069).
/// </summary>
internal static class HostModdingComposition
{
    public static void LogLoadedConfigAndMods(GameConfigStore config, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(logger);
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

    public static HostModdingRuntime Create(
        GameConfigStore config,
        WorldDirectory world,
        ChatService chat,
        WorldOutboundSink outboundSink,
        ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(chat);
        ArgumentNullException.ThrowIfNull(outboundSink);
        ArgumentNullException.ThrowIfNull(logger);

        ScriptRuntime scripts = ScriptRuntime.LoadFromMods(config.LoadedMods);
        IScriptContext? context = null;
        IWorldLifecycleObserver? observer = null;

        if (config.LoadedMods.Count > 0 || scripts.RuleCount > 0)
        {
            context = new WorldScriptContext(world, chat, outboundSink, () => world.CurrentTick, logger);
            if (scripts.RuleCount > 0)
            {
                observer = new WorldScriptObserver(scripts, context, () => world.CurrentTick, world.WorldSeed);
                world.LifecycleObserver = observer;
            }
        }

        return new HostModdingRuntime(config, scripts, context, observer);
    }

    public static void EmitWorldStarted(HostModdingRuntime modding, WorldDirectory world)
    {
        ArgumentNullException.ThrowIfNull(modding);
        ArgumentNullException.ThrowIfNull(world);

        if (modding.LifecycleObserver is not { } observer)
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
            observer.OnWorldEvent(in started);
        }
    }
}
