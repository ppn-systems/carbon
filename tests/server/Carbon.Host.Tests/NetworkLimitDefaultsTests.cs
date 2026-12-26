// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Net;
using FluentAssertions;
using Nalix.Environment.Configuration;
using Nalix.Environment.IO;
using Nalix.Network.Options;
using Nalix.Network.RateLimiting;
using Nalix.Runtime.Options;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// The seeded limits seen from one address that is not loopback: loopback is exempt from the connection quota, so no
/// live test on this machine meets it.
/// </summary>
public sealed class NetworkLimitDefaultsTests
{
    private const int Players = 32;

    [Fact]
    public void Seed_AFreshFile_LimitsRequestsPerConnection()
    {
        using Seeded seeded = new("[Hosting]\n");

        TokenBucketOptions bucket = seeded.Manager.Get<TokenBucketOptions>();

        bucket.Partition.Should().Be(RateLimitPartition.Connection);
        bucket.CapacityTokens.Should().Be(150);
        bucket.RefillTokensPerSecond.Should().Be(150);
        bucket.EndpointAggregateMultiplier.Should().Be(64, "32 players at their own limits stay at half the ceiling");
    }

    [Fact]
    public void Seed_AValueTheOperatorWroteBeforeTheFirstRun_IsNotOverwritten()
    {
        using Seeded seeded = new(
            "[TokenBucket]\nCapacityTokens = 7\n[ConnectionQuota]\nMaxConnectionsPerIpAddress = 3\n[ConnectionGuard]\nMaxPacketPerSecond = 500\n");

        seeded.Manager.Get<TokenBucketOptions>().CapacityTokens.Should().Be(7);
        seeded.Manager.Get<TokenBucketOptions>().RefillTokensPerSecond.Should().Be(150, "the file did not name it");
        seeded.Manager.Get<ConnectionQuotaOptions>().MaxConnectionsPerIpAddress.Should().Be(3);
        seeded.Manager.Get<ConnectionGuardOptions>().MaxPacketPerSecond.Should().Be(500);
    }

    /// <summary>What a real first run finds: the package has written its own defaults before the host seeds.</summary>
    [Fact]
    public void Seed_AFileHoldingThePackagesDefaults_IsReplaced()
    {
        using Seeded seeded = new("[TokenBucket]\nCapacityTokens = 64\nRefillTokensPerSecond = 32\nPartition = Endpoint\n");

        seeded.Manager.Get<TokenBucketOptions>().Partition.Should().Be(RateLimitPartition.Connection);
        seeded.Manager.Get<TokenBucketOptions>().CapacityTokens.Should().Be(150);
    }

    [Fact]
    public void SeededQuota_EveryPlayerOfOneAddressReconnectsAtOnce_IsNeitherRefusedNorBanned()
    {
        using Seeded seeded = new("[Hosting]\n");
        using ConnectionGuard guard = new(seeded.Manager.Get<ConnectionQuotaOptions>());

        ReconnectAll(guard, AnAddress()).Should().BeTrue("a restarted server takes its players back at once");
        guard.TryAccept(new IPEndPoint(IPAddress.Parse(AnAddress()), 40_000)).Should().BeTrue("another address is not touched");
    }

    [Fact]
    public void ShippedQuota_EveryPlayerOfOneAddressReconnectsAtOnce_IsRefused()
    {
        using ConnectionGuard guard = new(new ConnectionQuotaOptions());

        ReconnectAll(guard, AnAddress()).Should().BeFalse("the package's own limits are for one player at an address");
    }

    /// <summary>A new address each time: the package keeps its bans on disk, so a failed run must not poison the next.</summary>
    private static string AnAddress()
    {
        byte[] bytes = Guid.NewGuid().ToByteArray();
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"198.18.{bytes[0]}.{bytes[1]}");
    }

    /// <summary>
    /// Two attempts from each client, the first closed at once: a restart costs one, and this leaves room for a second try.
    /// </summary>
    private static bool ReconnectAll(ConnectionGuard guard, string address)
    {
        bool accepted = true;
        for (int i = 0; i < Players; i++)
        {
            IPEndPoint first = new(IPAddress.Parse(address), 40_000 + (i * 2));
            if (guard.TryAccept(first))
            {
                guard.Release(first);
            }
            else
            {
                accepted = false;
            }

            accepted &= guard.TryAccept(new IPEndPoint(first.Address, first.Port + 1));
        }

        return accepted;
    }

    [Fact]
    public void Seed_ConnectionQuota_HoldsTheDecidedValues()
    {
        using Seeded seeded = new("[Hosting]\n");

        ConnectionQuotaOptions quota = seeded.Manager.Get<ConnectionQuotaOptions>();

        quota.MaxConnectionsPerIpAddress.Should().Be(64);
        quota.MaxConnectionsPerWindow.Should().Be(128);
        quota.ConnectionRateWindow.Should().Be(TimeSpan.FromSeconds(5));
        quota.MaxConnectionsPerSubnet.Should().Be(1024);
        quota.MaxSubnetConnectionsPerWindow.Should().Be(512);
    }

    private sealed class Seeded : IDisposable
    {
        private readonly string _path = Path.Combine(Directories.ConfigurationDirectory, $"limits-{Guid.NewGuid():N}.ini");

        public Seeded(string content)
        {
            _ = Directory.CreateDirectory(Directories.ConfigurationDirectory);
            File.WriteAllText(_path, content);
            this.Manager = new ConfigurationManager();
            this.Manager.SetConfigFilePath(_path, autoReload: false);
            Startup.SeedDefaultNetworkOptions(this.Manager);
        }

        public ConfigurationManager Manager { get; }

        public void Dispose()
        {
            this.Manager.Dispose();
            File.Delete(_path);
        }
    }
}
