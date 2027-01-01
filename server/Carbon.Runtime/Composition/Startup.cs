// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Application.World;
using Carbon.Handlers.Session;
using Carbon.Maps.Networking;
using Carbon.Runtime.Composition.Accounts;
using Carbon.Runtime.Composition.Bindings;
using Carbon.Runtime.Composition.Commands;
using Carbon.Runtime.Composition.Community;
using Carbon.Runtime.Composition.Network;
using Carbon.Runtime.Configuration;
using Carbon.Runtime.Configuration.Streaming;
using Carbon.Runtime.Launch;
using Carbon.Runtime.Networking.Columns;
using Carbon.Runtime.Networking.Rows;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Options;
using Nalix.Environment.Configuration;
using Nalix.Environment.Options;
using Nalix.Framework.Injection;
using Nalix.Framework.Memory.Buffers;
using Nalix.Framework.Memory.Pools;
using Nalix.Hosting;
using Nalix.Hosting.Protocols;
using Nalix.Network.Connections;
using Nalix.Network.Options;
using Nalix.Observability;

namespace Carbon.Runtime.Composition;

/// <summary>
/// Configures dependency registrations, packet handler bindings, security, and network listeners for <c>Carbon.Host</c>.
/// </summary>
internal static class Startup
{
    /// <summary>Builds the configured <see cref="NetworkApplication"/> without starting listeners.</summary>
    /// <remarks>
    /// <paramref name="config"/> is the server-authoritative gameplay config (ADR-014). Every reload that changes it pushes
    /// the new manifest to all signed-in clients.
    /// </remarks>
    internal static NetworkApplication Build(
        NetworkEndpoint endpoint,
        SignInParts signIn,
        WorldDirectory world,
        CommunityParts community,
        CommandPorts commands,
        GameConfigStore config,
        ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentNullException.ThrowIfNull(signIn);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(community);
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(logger);

        ConfigureObjectPools();

        ConfigManifestBroadcaster broadcaster = new(config, signIn.Transports, logger, shutdownToken: endpoint.Stop);
        config.ManifestChanged += broadcaster.OnManifestChanged;
        config.AssetManifestChanged += broadcaster.OnAssetManifestChanged;

        // No UseSessions, so no transport is ever resumed: a resumed session of the package cannot be signed in to (its
        // frame counts start over and pass for replays), and nothing a closed connection held outlives it.
        INetworkApplicationBuilder builder = NetworkApplication.CreateBuilder()
            .UseLogger(logger)
            .UseGroups()
            .UseTimeSync()
            .UseSystemControl()
            .UseSecureConnections();

        if (endpoint.Observability is { } observability)
        {
            builder = builder.UseObservability(options =>
            {
                options.PrivateKeyPath = observability.PrivateKeyPath;
                options.HistoryDirectory = observability.HistoryDirectory;
            });
        }

        WorldPorts ports = new(world);
        builder = AccountHandlerBindings.Map(builder, signIn, world, commands, config, logger);
        builder = WorldHandlerBindings.Map(builder, ports, world, signIn.Transports);
        builder = CommunityHandlerBindings.Map(builder, community, ports, signIn.Transports);
        builder = CommandHandlerBindings.Map(builder, commands, signIn, endpoint.Stop, logger);
        builder = DispatchBindings.Configure(builder, [new SpectatorGate(world, signIn.Transports), .. endpoint.Probes], logger);
        // NALIX044 looks for MapTcp only in the method that calls Build.
        builder = DispatchBindings.BindTransports(builder.MapTcp<DefaultProtocol>(), endpoint.Listeners);

        // Pass on the instances Carbon already resolves: registering another one disposes the previous one, which would
        // drop its connections and split buffers across two pools.
#pragma warning disable CA2000 // InstanceManager owns both and disposes them; Build must not.
        _ = builder
            .UseConnectionHub(InstanceManager.Instance.GetExistingInstance<IConnectionHub>() ?? new ConnectionHub())
            .UseBufferPoolManager(InstanceManager.Instance.GetExistingInstance<IBufferPoolManager>() ?? new BufferPoolManager());
#pragma warning restore CA2000

        signIn.Transports.ConfigureStreamClosedCallback(streamConnectionId =>
        {
            signIn.Roles.ClearSession(streamConnectionId);
            commands.Dispatcher.ClearConnection(streamConnectionId);
            _ = world.LeaveWorld(streamConnectionId);
            signIn.Seats.Leave(streamConnectionId);
        });

        return builder.Build();
    }

    /// <summary>
    /// Seeds Carbon's tuned runtime and network defaults into Nalix <see cref="ConfigurationManager"/> on first run
    /// (when the active INI file does not yet exist on disk) without overwriting existing operator edits.
    /// </summary>
    internal static void SeedDefaultNetworkOptions(ConfigurationManager manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        if (ContainsSection(manager.ConfigFilePath, "[HostRuntime]"))
        {
            return;
        }

        _ = manager.Get<HostRuntimeOptions>();

        _ = manager.Get<ConnectionHubOptions>();
        manager.UpdateValue<ConnectionHubOptions>(nameof(ConnectionHubOptions.IsEnableLatency), false);

        _ = manager.Get<NetworkSocketOptions>();
        manager.UpdateValue<NetworkSocketOptions>(nameof(NetworkSocketOptions.Port), (ushort)57207);
        manager.UpdateValue<NetworkSocketOptions>(nameof(NetworkSocketOptions.NoDelay), true);
        manager.UpdateValue<NetworkSocketOptions>(nameof(NetworkSocketOptions.KeepAlive), true);
        manager.UpdateValue<NetworkSocketOptions>(nameof(NetworkSocketOptions.MaxParallel), 4);

        _ = manager.Get<DatagramOptions>();
        manager.UpdateValue<DatagramOptions>(nameof(DatagramOptions.MaxSessions), 2000);
        manager.UpdateValue<DatagramOptions>(nameof(DatagramOptions.TicketLifetimeSeconds), 30);
        manager.UpdateValue<DatagramOptions>(nameof(DatagramOptions.ReceiveWorkers), 2);

        _ = manager.Get<DatagramEngineOptions>();
        manager.UpdateValue<DatagramEngineOptions>(nameof(DatagramEngineOptions.ChannelCount), 8);
        manager.UpdateValue<DatagramEngineOptions>(nameof(DatagramEngineOptions.IdleTimeoutMs), 60_000);
        manager.UpdateValue<DatagramEngineOptions>(nameof(DatagramEngineOptions.UnreliableExpiryMs), 100);

        _ = manager.Get<NetworkWebSocketOptions>();
        manager.UpdateValue<NetworkWebSocketOptions>(nameof(NetworkWebSocketOptions.Host), "localhost");
        manager.UpdateValue<NetworkWebSocketOptions>(nameof(NetworkWebSocketOptions.Port), (ushort)57206);
        manager.UpdateValue<NetworkWebSocketOptions>(nameof(NetworkWebSocketOptions.Path), "/ws/");
        manager.UpdateValue<NetworkWebSocketOptions>(nameof(NetworkWebSocketOptions.MaxMessageSize), 128 * 1024);

        NetworkLimitDefaults.Seed(manager);
        _ = manager.Get<SecurityOptions>();

        manager.Flush();
        WarnAboutPasswordHashing(manager.ConfigFilePath);
        manager.ReloadAll();
    }

    /// <summary>Says in the file what the package's own comment does not: what a change of the count does (ADR-131).</summary>
    private static void WarnAboutPasswordHashing(string filePath)
    {
        List<string> lines = [.. File.ReadAllLines(filePath)];
        int header = lines.FindIndex(static line => line.AsSpan().Trim().SequenceEqual("[Security]"));
        if (header >= 0)
        {
            lines.Insert(header + 1, "; Pbkdf2Iterations may be raised at any time: each password carries its own count and is hashed again at its next right sign-in. Lowering it changes nothing stored.");
            File.WriteAllLines(filePath, lines);
        }
    }

    private static void ConfigureObjectPools()
    {
        _ = ObjectPool.Default.SetMaxCapacity<DeltaColumns>(256);
        _ = ObjectPool.Default.SetMaxCapacity<StatusEffectRows>(128);
        _ = ObjectPool.Default.SetMaxCapacity<CooldownRows>(128);
        _ = ObjectPool.Default.SetMaxCapacity<TraderStockRows>(64);
        _ = ObjectPool.Default.SetMaxCapacity<ChunkDeltaColumns>(64);
    }

    private static bool ContainsSection(string filePath, string sectionHeader)
    {
        if (!File.Exists(filePath))
        {
            return false;
        }

        foreach (string line in File.ReadLines(filePath))
        {
            if (line.AsSpan().Trim().Equals(sectionHeader, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
