// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Hosting.Launch;
using Nalix.Environment.Configuration;
using Nalix.Framework.Injection;
using Nalix.Hosting;
using Nalix.Runtime.Middleware.Standard;
using Nalix.Runtime.Options;
using Nalix.Runtime.Throttling;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// The request limits of the process, for a test that hosts a server and runs without parallel tests. A host reads them
/// when it is built.
/// </summary>
internal static class RequestLimits
{
    /// <summary>Puts <paramref name="limits"/> in force and returns what puts the earlier ones back.</summary>
    public static Action Apply(TokenBucketOptions limits)
    {
        DropLimiters();
        TokenBucketOptions live = ConfigurationManager.Instance.Get<TokenBucketOptions>();
        (RateLimitPartition partition, int capacity, double refill, int multiplier) =
            (live.Partition, live.CapacityTokens, live.RefillTokensPerSecond, live.EndpointAggregateMultiplier);
        (live.Partition, live.CapacityTokens, live.RefillTokensPerSecond, live.EndpointAggregateMultiplier) =
            (limits.Partition, limits.CapacityTokens, limits.RefillTokensPerSecond, limits.EndpointAggregateMultiplier);
        return () =>
        {
            (live.Partition, live.CapacityTokens, live.RefillTokensPerSecond, live.EndpointAggregateMultiplier) =
                (partition, capacity, refill, multiplier);
            DropLimiters();
        };
    }

    /// <summary>
    /// Puts the limits a host seeds in force, with nothing counted against any address. The package's own limits count by
    /// address for the whole process, so one test's lockout of the loopback address would refuse the next test's sign-in.
    /// </summary>
    public static void ApplyTheHosts()
    {
        // Points the process at server.ini, as the host's first step does.
        _ = NetworkApplication.CreateBuilder();
        ConfigurationManager manager = ConfigurationManager.Instance;
        NetworkLimitDefaults.Seed(manager);
        manager.Flush();
        manager.ReloadAll();
        DropLimiters();
    }

    // The process keeps the limiter it built first, with the options and the spent budget of that run.
    private static void DropLimiters()
    {
        _ = InstanceManager.Instance.RemoveInstance(typeof(TokenBucketLimiter));
        _ = InstanceManager.Instance.RemoveInstance(typeof(PolicyRateLimiter));
        _ = InstanceManager.Instance.RemoveInstance(typeof(RateLimitMiddleware));
    }
}
