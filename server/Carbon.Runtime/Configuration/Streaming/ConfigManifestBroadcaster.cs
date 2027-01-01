// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Modding;
using Carbon.Contracts.Config.Documents.S2C;
using Carbon.Contracts.Config.ModAssets.S2C;
using Carbon.Handlers.Session;
using Carbon.Runtime.Configuration.Reload;
using Carbon.Runtime.Networking;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Framework.Injection;
using Nalix.Network.Connections;
using Nalix.Runtime.Extensions;

namespace Carbon.Runtime.Configuration.Streaming;

/// <summary>
/// Pushes updated config and server mod asset manifests to every signed-in stream connection after a reload changes them
/// (ADR-014 D7, ADR-071).
/// </summary>
internal sealed class ConfigManifestBroadcaster
{
    private readonly GameConfigStore _config;
    private readonly SessionTransportRegistry _transportRegistry;
    private readonly ILogger _logger;
    private readonly Func<IConnectionGroupRegistry?> _groupRegistryResolver;
    private readonly CancellationToken _shutdownToken;
    private readonly Lock _gate = new();
    private readonly HashSet<Task> _inFlight = [];

    /// <summary>Initializes a new instance of the <see cref="ConfigManifestBroadcaster"/> class.</summary>
    public ConfigManifestBroadcaster(
        GameConfigStore config,
        SessionTransportRegistry transportRegistry,
        ILogger logger,
        Func<IConnectionGroupRegistry?>? groupRegistryResolver = null,
        CancellationToken shutdownToken = default)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _transportRegistry = transportRegistry ?? throw new ArgumentNullException(nameof(transportRegistry));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _groupRegistryResolver = groupRegistryResolver ?? (static () => InstanceManager.Instance.GetExistingInstance<IConnectionGroupRegistry>());
        _shutdownToken = shutdownToken;
        if (shutdownToken.CanBeCanceled)
        {
            _ = shutdownToken.Register(static state => ((ConfigManifestBroadcaster)state!).DetachOnShutdown(), this);
        }
    }

    /// <summary>Handles <see cref="GameConfigStore.ManifestChanged"/>.</summary>
    /// <param name="result">Reload outcome.</param>
    public void OnManifestChanged(ConfigManifestChange result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (_shutdownToken.IsCancellationRequested)
        {
            return;
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Config manifest v{Version}: changed [{Changed}], removed [{Removed}]; pushing to signed-in clients.",
                result.ManifestVersion,
                string.Join(", ", result.Changed),
                string.Join(", ", result.Removed));
        }

        IConnectionHub? hub = _transportRegistry.ResolveHub();
        if (hub is null)
        {
            return;
        }

        this.TrackBroadcast(this.BroadcastManifestAsync(hub));
    }

    /// <summary>Handles <see cref="GameConfigStore.AssetManifestChanged"/> (ADR-071).</summary>
    public void OnAssetManifestChanged(ServerModAssetReloadOutcome result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (_shutdownToken.IsCancellationRequested)
        {
            return;
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Mod asset manifest v{Version}: {ModCount} server mods, {AssetCount} synced assets; pushing to signed-in clients.",
                result.ManifestVersion,
                result.ServerMods.Count,
                result.AssetCount);
        }

        IConnectionHub? hub = _transportRegistry.ResolveHub();
        if (hub is null)
        {
            return;
        }

        this.TrackBroadcast(this.BroadcastAssetManifestAsync(hub));
    }

    internal async Task BroadcastManifestAsync(IConnectionHub hub, CancellationToken cancellationToken = default)
    {
        using ConfigManifestChangedEvent manifest = _config.CreateManifest();
        await this.BroadcastPacketAsync(hub, manifest, "Config manifest", cancellationToken).ConfigureAwait(false);
    }

    internal async Task BroadcastAssetManifestAsync(IConnectionHub hub, CancellationToken cancellationToken = default)
    {
        using ModAssetManifestChangedEvent manifest = _config.CreateAssetManifest();
        await this.BroadcastPacketAsync(hub, manifest, "Mod asset manifest", cancellationToken).ConfigureAwait(false);
    }

    private async Task BroadcastPacketAsync<TPacket>(
        IConnectionHub hub,
        TPacket packet,
        string label,
        CancellationToken cancellationToken)
        where TPacket : class, IPacket
    {
        if (_shutdownToken.IsCancellationRequested || cancellationToken.IsCancellationRequested)
        {
            return;
        }

        CancellationTokenSource? linked = null;
        CancellationToken ct;
        if (_shutdownToken.CanBeCanceled && cancellationToken.CanBeCanceled)
        {
            linked = CancellationTokenSource.CreateLinkedTokenSource(_shutdownToken, cancellationToken);
            ct = linked.Token;
        }
        else
        {
            ct = cancellationToken.CanBeCanceled ? cancellationToken : _shutdownToken;
        }

        try
        {
            IConnectionGroupRegistry? groups = _groupRegistryResolver();
            if (groups is not null &&
                groups.GetGroupMembers(ConnectionGroupNames.Authenticated).Count == 0)
            {
                return;
            }

            if (hub is IConnectionBroadcaster broadcaster)
            {
                if (groups is not null)
                {
                    await broadcaster.MulticastAsync(groups, ConnectionGroupNames.Authenticated, packet, new AuthenticatedPacketSender<TPacket>(_logger, label), ct).ConfigureAwait(false);
                    return;
                }

                await broadcaster.BroadcastAsync(packet, new AuthenticatedPacketSender<TPacket>(_logger, label), ct).ConfigureAwait(false);
                return;
            }

            AuthenticatedPacketSender<TPacket> sender = new(_logger, label);
            foreach (IConnection connection in hub.ListConnections())
            {
                TPacket snapshot = packet;
                await sender.SendAsync(connection, ref snapshot, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "{Label} broadcast failed.", label);
        }
        finally
        {
            linked?.Dispose();
        }
    }

    private void DetachOnShutdown()
    {
        _config.ManifestChanged -= this.OnManifestChanged;
        _config.AssetManifestChanged -= this.OnAssetManifestChanged;
    }

    private void TrackBroadcast(Task task)
    {
        if (task.IsCompleted)
        {
            return;
        }

        lock (_gate)
        {
            _ = _inFlight.Add(task);
        }

        _ = task.ContinueWith(
            static (completed, state) =>
            {
                ConfigManifestBroadcaster self = (ConfigManifestBroadcaster)state!;
                lock (self._gate)
                {
                    _ = self._inFlight.Remove(completed);
                }
            },
            this,
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private readonly struct AuthenticatedPacketSender<TPacket>(ILogger logger, string label) : IConnectionSender<TPacket>
        where TPacket : class, IPacket
    {
        public ValueTask SendAsync(IConnection connection, ref TPacket state, CancellationToken cancellationToken)
        {
            if (connection is DatagramConnection
                || connection.Level < PermissionLevel.USER
                || !connection.TryGetAccountId(out _))
            {
                return ValueTask.CompletedTask;
            }

            return SendSingleAsync(connection, state, logger, label, cancellationToken);
        }

        private static async ValueTask SendSingleAsync(
            IConnection connection,
            TPacket packet,
            ILogger logger,
            string label,
            CancellationToken cancellationToken)
        {
            try
            {
                bool encrypt = connection.Algorithm != CipherSuiteType.None;
                await connection.SendAsync(packet, enableEncrypt: encrypt, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                logger.LogWarning(ex, "{Label} push to connection {ConnectionId} failed.", label, connection.ConnectionId);
            }
        }
    }
}
