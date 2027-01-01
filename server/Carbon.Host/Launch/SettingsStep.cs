// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Hosting.Composition;
using Carbon.Hosting.Launch;
using Carbon.Hosting.Lifecycle;
using Nalix.Environment.Configuration;
using Nalix.Hosting;

namespace Carbon.Host.Launch;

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
            if (LaunchCheck.LacksSecret(launch))
            {
                throw new RefusedStartException(LaunchCheck.SecretRequired);
            }

            return new HostSettings(launch, OperationsVariables.Read(Environment.GetEnvironmentVariable));
        }
        catch (RefusedSettingException refused)
        {
            throw new RefusedStartException(refused.Message, refused);
        }
    }
}
