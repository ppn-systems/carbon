// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Runtime.Composition.Network;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Launch;
using Carbon.Runtime.Lifecycle;
using Nalix.Environment.Configuration;
using Nalix.Hosting;

namespace Carbon.Host.Launch;

/// <summary>The first step: the file, the variables and the arguments, read into <see cref="ServerSettings"/>.</summary>
internal static class SettingsReader
{
    /// <summary>Reads the settings.</summary>
    /// <exception cref="RefusedStartException">The operator wrote something the server does not take.</exception>
    public static ServerSettings Read(string[] args)
    {
        // Ensure Nalix.Hosting's module initializer runs first so ConfigurationManager points to server.ini (not default.ini).
        _ = NetworkApplication.CreateBuilder();
        NetworkComposition.SeedDefaultNetworkOptions(ConfigurationManager.Instance);

        try
        {
            ServerLaunch launch = LaunchReader.Read(
                ConfigurationManager.Instance.Get<HostRuntimeOptions>(), Environment.GetEnvironmentVariable, args);
            if (LaunchCheck.LacksSecret(launch))
            {
                throw new RefusedStartException(LaunchCheck.SecretRequired);
            }

            return new ServerSettings(launch, OperationsVariables.Read(Environment.GetEnvironmentVariable));
        }
        catch (RefusedSettingException refused)
        {
            throw new RefusedStartException(refused.Message, refused);
        }
    }
}
