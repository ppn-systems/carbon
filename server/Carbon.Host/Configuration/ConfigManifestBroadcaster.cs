// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.ConfigStore;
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
    private readonly ConfigRepository _config;
    private readonly SessionTransportRegistry _transportRegistry;
    private readonly ILogger _logger;
    private readonly Func<IConnectionGroupRegistry?> _groupRegistryResolver;

    /// <summary>Initializes a new instance of the <see cref="ConfigManifestBroadcaster"/> class.</summary>
    public ConfigManifestBroadcaster(
        ConfigRepository config,
        SessionTransportRegistry transportRegistry,
        ILogger logger,
        Func<IConnectionGroupRegistry?>? groupRegistryResolver = null)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _transportRegistry = transportRegistry ?? throw new ArgumentNullException(nameof(transportRegistry));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _groupRegistryResolver = groupRegistryResolver ?? (static () => InstanceManager.Instance.GetExistingInstance<IConnectionGroupRegistry>());
    }

    /// <summary>Handles <see cref="ConfigRepository.ManifestChanged"/>.</summary>
    /// <param name="result">Reload outcome.</param>
    public void OnManifestChanged(ConfigReloadResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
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

        _ = this.BroadcastManifestAsync(hub);
    }

    internal async Task BroadcastManifestAsync(IConnectionHub hub)
    {
        try
        {
            using ConfigManifest manifest = _config.CreateManifest();
            if (hub is IConnectionBroadcaster broadcaster)
            {
                if (_groupRegistryResolver() is { } groups &&
                    groups.GetGroupMembers(ConnectionGroupNames.Authenticated).Count > 0)
                {
                    await broadcaster.MulticastAsync(groups, ConnectionGroupNames.Authenticated, manifest, enableEncrypt: true, CancellationToken.None).ConfigureAwait(false);
                    return;
                }

                await broadcaster.BroadcastAsync(manifest, new AuthenticatedManifestSender(_logger), CancellationToken.None).ConfigureAwait(false);
                return;
            }

            AuthenticatedManifestSender sender = new(_logger);
            foreach (IConnection connection in hub.ListConnections())
            {
                ConfigManifest snapshot = manifest;
                await sender.SendAsync(connection, ref snapshot, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Config manifest broadcast failed.");
        }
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
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                logger.LogWarning(ex, "Config manifest push to connection {ConnectionId} failed.", connection.ConnectionId);
            }
        }
    }
}
