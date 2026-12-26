// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Host.Configuration;
using Carbon.Host.Lifecycle;
using Carbon.Infrastructure.Configuration;
using Nalix.Environment.Configuration;
using Nalix.Hosting;

namespace Carbon.Host.Composition;

/// <summary>The first step: the file, the variables and the arguments, read into <see cref="HostSettings"/>.</summary>
internal static class SettingsStep
{
    /// <summary>Reads the settings.</summary>
    /// <exception cref="RefusedStartException">The operator wrote something the server does not take.</exception>
    public static HostSettings Read(string[] args)
    {
        // Ensure Nalix.Hosting's module initializer runs first so ConfigurationManager points to server.ini (not default.ini).
        _ = NetworkApplication.CreateBuilder();
        Startup.SeedDefaultNetworkOptions(ConfigurationManager.Instance);

        try
        {
            ServerLaunch launch = LaunchReader.Read(
                ConfigurationManager.Instance.Get<HostRuntimeOptions>(), Environment.GetEnvironmentVariable, args);
            return launch.Singleplayer is { Secret.Length: < 16 }
                ? throw new RefusedStartException("Singleplayer mode requires CARBON_SINGLEPLAYER_SECRET (at least 16 characters).")
                : new HostSettings(launch, OperationsOptions.FromEnvironment(Environment.GetEnvironmentVariable));
        }
        catch (RefusedSettingException refused)
        {
            throw new RefusedStartException(refused.Message, refused);
        }
    }
}
