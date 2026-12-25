// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Nalix.Environment.Configuration;
using Nalix.Environment.Configuration.Binding;
using Nalix.Network.Options;
using Nalix.Runtime.Options;

namespace Carbon.Host;

/// <summary>
/// The network limits Carbon depends on, written into <c>server.ini</c> on the first run. Every player of one house,
/// cafe or mobile operator has the same address, so what one player sends is limited per connection
/// (<c>docs/server-settings.md</c>).
/// </summary>
internal static class NetworkLimitDefaults
{
    /// <summary>
    /// Requests one connection may send at once, and every second after that: twice the 75 of an honest client's worst
    /// second (30 moves, 30 attacks, 10 hotbar changes, 5 dialog requests).
    /// </summary>
    public const int RequestsPerConnection = 150;

    /// <summary>Connections open at once from one address.</summary>
    public const int ConnectionsPerAddress = 64;

    /// <summary>
    /// Attempts one address may make in the rate window (5 s). The package halves this for attempts that follow each
    /// other quickly and bans the address that passes it. After a restart every client makes two: a resume the new
    /// server refuses, then a fresh connection. Half of this is therefore 32 players at once.
    /// </summary>
    public const int ConnectionAttemptsPerAddress = 128;

    /// <summary>Connections open at once from one /24 (or /48) subnet.</summary>
    public const int ConnectionsPerSubnet = 1024;

    /// <summary>Attempts one subnet may make in the rate window.</summary>
    public const int ConnectionAttemptsPerSubnet = 512;

    /// <summary>
    /// Ceiling of one address as a multiple of each per-connection limit. Equal to the connections it may hold, so
    /// players inside their own limits never meet it; it only bounds an address that keeps opening new connections.
    /// </summary>
    public const int AddressCeilingMultiplier = ConnectionsPerAddress;

    /// <summary>Connections open at once from all addresses.</summary>
    public const int Connections = 2000;

    /// <summary>Packets per second after which one connection is cut off.</summary>
    public const int PacketsPerSecondPerConnection = 240;

    /// <summary>Errors per minute after which one connection is cut off.</summary>
    public const int ErrorsPerConnection = 50;

    /// <summary>
    /// Replaces the package's default with Carbon's for every limit. The package writes its own defaults into the file
    /// before the host runs, so a value that differs from them is one the operator wrote, and it stays.
    /// </summary>
    public static void Seed(ConfigurationManager manager)
    {
        TokenBucketOptions bucket = manager.Get<TokenBucketOptions>();
        TokenBucketOptions packageBucket = new();
        Replace<TokenBucketOptions, RateLimitPartition>(
            manager, nameof(TokenBucketOptions.Partition), bucket.Partition, packageBucket.Partition, RateLimitPartition.Connection);
        Replace<TokenBucketOptions, int>(
            manager, nameof(TokenBucketOptions.CapacityTokens), bucket.CapacityTokens, packageBucket.CapacityTokens, RequestsPerConnection);
        Replace<TokenBucketOptions, double>(
            manager, nameof(TokenBucketOptions.RefillTokensPerSecond), bucket.RefillTokensPerSecond, packageBucket.RefillTokensPerSecond, RequestsPerConnection);
        Replace<TokenBucketOptions, int>(
            manager, nameof(TokenBucketOptions.EndpointAggregateMultiplier), bucket.EndpointAggregateMultiplier,
            packageBucket.EndpointAggregateMultiplier, AddressCeilingMultiplier);

        ConnectionQuotaOptions quota = manager.Get<ConnectionQuotaOptions>();
        ConnectionQuotaOptions packageQuota = new();
        Replace<ConnectionQuotaOptions, int>(
            manager, nameof(ConnectionQuotaOptions.MaxConnectionsPerIpAddress), quota.MaxConnectionsPerIpAddress,
            packageQuota.MaxConnectionsPerIpAddress, ConnectionsPerAddress);
        Replace<ConnectionQuotaOptions, int>(
            manager, nameof(ConnectionQuotaOptions.MaxConnectionsPerWindow), quota.MaxConnectionsPerWindow,
            packageQuota.MaxConnectionsPerWindow, ConnectionAttemptsPerAddress);
        Replace<ConnectionQuotaOptions, int>(
            manager, nameof(ConnectionQuotaOptions.MaxConnectionsPerSubnet), quota.MaxConnectionsPerSubnet,
            packageQuota.MaxConnectionsPerSubnet, ConnectionsPerSubnet);
        Replace<ConnectionQuotaOptions, int>(
            manager, nameof(ConnectionQuotaOptions.MaxSubnetConnectionsPerWindow), quota.MaxSubnetConnectionsPerWindow,
            packageQuota.MaxSubnetConnectionsPerWindow, ConnectionAttemptsPerSubnet);

        ConnectionGuardOptions guard = manager.Get<ConnectionGuardOptions>();
        ConnectionGuardOptions packageGuard = new();
        Replace<ConnectionGuardOptions, int>(
            manager, nameof(ConnectionGuardOptions.MaxConnections), guard.MaxConnections, packageGuard.MaxConnections, Connections);
        Replace<ConnectionGuardOptions, int>(
            manager, nameof(ConnectionGuardOptions.MaxPacketPerSecond), guard.MaxPacketPerSecond, packageGuard.MaxPacketPerSecond,
            PacketsPerSecondPerConnection);
        Replace<ConnectionGuardOptions, int>(
            manager, nameof(ConnectionGuardOptions.MaxErrorThreshold), guard.MaxErrorThreshold, packageGuard.MaxErrorThreshold,
            ErrorsPerConnection);
        Replace<ConnectionGuardOptions, bool>(
            manager, nameof(ConnectionGuardOptions.EnableProgressiveBanning), guard.EnableProgressiveBanning,
            packageGuard.EnableProgressiveBanning, true);
    }

    private static void Replace<TOptions, TValue>(ConfigurationManager manager, string key, TValue current, TValue package, TValue value)
        where TOptions : ConfigurationLoader, new()
        where TValue : notnull
    {
        if (EqualityComparer<TValue>.Default.Equals(current, package))
        {
            manager.UpdateValue<TOptions>(key, value);
        }
    }
}
