// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Infrastructure.Config;
using Carbon.Contracts.Config.S2C;
using Carbon.Handlers.Session;
using Carbon.Host.Networking;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Security;
using Nalix.Framework.Injection;
using Nalix.Network.Connections;
using Nalix.Runtime.Extensions;

namespace Carbon.Host.Configuration;

/// <summary>
/// Pushes the new config manifest to every signed-in stream connection after a reload changes it, so clients
/// re-download exactly the documents whose hash changed (ADR-014 D7).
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
    public void OnManifestChanged(ConfigReloadOutcome result)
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

    internal async Task BroadcastManifestAsync(IConnectionHub hub, CancellationToken cancellationToken = default)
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

            using ConfigManifest manifest = _config.CreateManifest();
            if (hub is IConnectionBroadcaster broadcaster)
            {
                if (groups is not null)
                {
                    await broadcaster.MulticastAsync(groups, ConnectionGroupNames.Authenticated, manifest, new AuthenticatedManifestSender(_logger), ct).ConfigureAwait(false);
                    return;
                }

                await broadcaster.BroadcastAsync(manifest, new AuthenticatedManifestSender(_logger), ct).ConfigureAwait(false);
                return;
            }

            AuthenticatedManifestSender sender = new(_logger);
            foreach (IConnection connection in hub.ListConnections())
            {
                ConfigManifest snapshot = manifest;
                await sender.SendAsync(connection, ref snapshot, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Config manifest broadcast failed.");
        }
        finally
        {
            linked?.Dispose();
        }
    }

    private void DetachOnShutdown() => _config.ManifestChanged -= this.OnManifestChanged;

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

    private readonly struct AuthenticatedManifestSender(ILogger logger) : IConnectionSender<ConfigManifest>
    {
        public ValueTask SendAsync(IConnection connection, ref ConfigManifest state, CancellationToken cancellationToken)
        {
            if (connection is DatagramConnection
                || connection.Level < PermissionLevel.USER
                || !connection.TryGetAccountId(out _))
            {
                return ValueTask.CompletedTask;
            }

            return SendSingleAsync(connection, state, logger, cancellationToken);
        }

        private static async ValueTask SendSingleAsync(
            IConnection connection,
            ConfigManifest manifest,
            ILogger logger,
            CancellationToken cancellationToken)
        {
            try
            {
                bool encrypt = connection.Algorithm != CipherSuiteType.None;
                await connection.SendAsync(manifest, enableEncrypt: encrypt, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                logger.LogWarning(ex, "Config manifest push to connection {ConnectionId} failed.", connection.ConnectionId);
            }
        }
    }
}
