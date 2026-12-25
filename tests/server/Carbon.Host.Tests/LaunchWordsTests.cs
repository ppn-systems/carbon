// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Infrastructure.Configuration;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What every variable and launch argument of the host gives, and which words refuse the start.</summary>
public sealed class LaunchWordsTests
{
    private const string Secret = "0123456789abcdef";

    [Theory]
    [InlineData("CARBON_DB_PROVIDER", " Postgres ", "Provider", "Postgres")]
    [InlineData("CARBON_DB_PROVIDER", "SQLITE", "Provider", "Sqlite")]
    [InlineData("CARBON_DB_CONNECTION", "Data Source=a.db", "Connection", "Data Source=a.db")]
    [InlineData("CARBON_WORLD_SEED", "42", "Seed", "42")]
    [InlineData("CARBON_TICK_RATE", "30", "Seed", "1337")]
    [InlineData("CARBON_TCP_PORT", "59001", "TcpPort", "59001")]
    [InlineData("CARBON_UDP_PORT", "59002", "UdpPort", "59002")]
    [InlineData("CARBON_WS_HOST", " + ", "WebSocketHost", "+")]
    [InlineData("CARBON_WS_PORT", "59003", "WebSocketPort", "59003")]
    [InlineData("CARBON_WS_PORT", "59003", "WebSocket", "True")]
    [InlineData("CARBON_WS_PORT", "0", "WebSocket", "False")]
    [InlineData("CARBON_WS_PATH", "/ws/", "WebSocketPath", "/ws/")]
    [InlineData("CARBON_CONFIG_DIR", " /srv/config ", "ConfigDirectory", "/srv/config")]
    [InlineData("CARBON_MODS_DIR", "/srv/mods", "ModsDirectory", "/srv/mods")]
    [InlineData("CARBON_CONFIG_HOT_RELOAD", "0", "HotReload", "False")]
    [InlineData("CARBON_CONFIG_HOT_RELOAD", "1", "HotReload", "True")]
    [InlineData("CARBON_CONFIG_HOT_RELOAD", "false", "HotReload", "False")]
    [InlineData("CARBON_CONFIG_HOT_RELOAD", "TRUE", "HotReload", "True")]
    [InlineData("CARBON_GAMEPLAY_SECRET", "000102030405060708090A0B0C0D0E0F", "GameplaySecret", "True")]
    [InlineData("CARBON_GAMEPLAY_BOOT_SALT", "BEEF", "BootSalt", "48879")]
    [InlineData("CARBON_GAMEPLAY_EPOCH_SECONDS", "120", "Epoch", "120")]
    [InlineData("CARBON_SINGLEPLAYER", "1", "Singleplayer", "True")]
    [InlineData("CARBON_SINGLEPLAYER", "true", "Singleplayer", "True")]
    [InlineData("CARBON_SINGLEPLAYER", "0", "Singleplayer", "False")]
    [InlineData("CARBON_SINGLEPLAYER", "False", "Singleplayer", "False")]
    [InlineData("CARBON_PARENT_PID", "4242", "ParentPid", "4242")]
    [InlineData("CARBON_MAX_REGISTRATIONS_PER_ADDRESS", "0", "MaxRegistrations", "0")]
    [InlineData("CARBON_OWNER_ACCOUNTS", " alice, bob ", "Owners", "alice, bob")]
    public void Variable_SetRightly_IsTaken(string variable, string value, string setting, string expected)
    {
        Dictionary<string, string> env = new() { ["CARBON_DB_CONNECTION"] = "Host=db", [variable] = value };

        Read(env.GetValueOrDefault, setting).Should().Be(expected);
    }

    [Theory]
    [InlineData("CARBON_SINGLEPLAYER_SECRET", " 0123456789abcdef ", "SingleplayerSecret", Secret)]
    [InlineData("CARBON_SINGLEPLAYER_ALLOW_CHEATS", "1", "Cheats", "True")]
    [InlineData("CARBON_SINGLEPLAYER_ALLOW_CHEATS", "TRUE", "Cheats", "True")]
    [InlineData("CARBON_SINGLEPLAYER_ALLOW_CHEATS", "0", "Cheats", "False")]
    [InlineData("CARBON_SINGLEPLAYER_ALLOW_CHEATS", "false", "Cheats", "False")]
    [InlineData("CARBON_SINGLEPLAYER_DEFAULT_GAMEMODE", "creative", "GameMode", "Creative")]
    [InlineData("CARBON_SINGLEPLAYER_DEFAULT_GAMEMODE", "1", "GameMode", "Creative")]
    [InlineData("CARBON_SINGLEPLAYER_DEFAULT_GAMEMODE", "Survival", "GameMode", "Survival")]
    [InlineData("CARBON_SINGLEPLAYER_DEFAULT_GAMEMODE", "0", "GameMode", "Survival")]
    public void SingleplayerVariable_SetRightly_IsTaken(string variable, string value, string setting, string expected)
    {
        Dictionary<string, string> env = new() { [variable] = value };

        Read(env.GetValueOrDefault, setting, "--singleplayer").Should().Be(expected);
    }

    [Theory]
    [InlineData("Singleplayer", "True", "--singleplayer")]
    [InlineData("Cheats", "True", "--singleplayer", "--allow-cheats")]
    [InlineData("ParentPid", "5", "--parent-pid", "5")]
    [InlineData("ParentPid", "5", "--parent-pid=5")]
    [InlineData("ModsDirectory", "/m", "--mods-dir", " /m ")]
    [InlineData("ModsDirectory", "/m", "--mods-dir=/m")]
    [InlineData("Singleplayer", "False", "--verify-boot")]
    public void Argument_SetRightly_IsTaken(string setting, string expected, params string[] args) =>
        Read(_ => null, setting, args).Should().Be(expected);

    [Theory]
    [InlineData("CARBON_CONFIG_HOT_RELOAD", "off")]
    [InlineData("CARBON_SINGLEPLAYER", "yes")]
    [InlineData("CARBON_SINGLEPLAYER_ALLOW_CHEATS", "yes")]
    [InlineData("CARBON_SINGLEPLAYER_DEFAULT_GAMEMODE", "Creativ")]
    public void Variable_HoldingAWordThatIsNotUnderstood_RefusesTheStart(string variable, string value)
    {
        Action read = () => Read(name => name == variable ? value : null, "Seed");

        read.Should().Throw<InvalidOperationException>().WithMessage($"{variable} must be *'{value}'*");
    }

    [Theory]
    [InlineData("--singelplayer", "--singelplayer")]
    [InlineData("--singleplayer=1", "--singleplayer=1")]
    [InlineData("server", "server")]
    [InlineData("--parent-pid", "--parent-pid")]
    [InlineData("--parent-pid", "--parent-pid", "abc")]
    [InlineData("--parent-pid", "--parent-pid=0")]
    [InlineData("--mods-dir", "--mods-dir")]
    [InlineData("--mods-dir", "--mods-dir=")]
    [InlineData("--mods-dir", "--mods-dir", "--singleplayer")]
    public void Argument_UnknownOrWithoutARightValue_RefusesTheStartAndNamesIt(string named, params string[] args)
    {
        Action read = () => Read(_ => null, "Seed", args);

        read.Should().Throw<InvalidOperationException>().WithMessage($"*{named}*");
    }

    private static string Read(Func<string, string?> env, string setting, params string[] args)
    {
        ServerLaunch launch = LaunchReader.Read(new HostRuntimeOptions(), env, args);
        object? value = setting switch
        {
            "Provider" => launch.Database.Provider,
            "Connection" => launch.Database.ConnectionString,
            "Seed" => launch.World.Seed,
            "TcpPort" => launch.Listeners.TcpPort,
            "UdpPort" => launch.Listeners.UdpPort,
            "WebSocketHost" => launch.Listeners.WebSocketHost,
            "WebSocketPort" => launch.Listeners.WebSocketPort,
            "WebSocket" => launch.Listeners.WebSocketEnabled,
            "WebSocketPath" => launch.Listeners.WebSocketPath,
            "ConfigDirectory" => launch.Content.ConfigDirectory,
            "ModsDirectory" => launch.Content.ModsDirectory,
            "HotReload" => launch.Content.HotReload,
            "GameplaySecret" => launch.Entropy.Secret.HasValue,
            "BootSalt" => launch.Entropy.BootSalt,
            "Epoch" => launch.Entropy.EpochSeconds,
            "Singleplayer" => launch.Singleplayer is not null,
            "SingleplayerSecret" => launch.Singleplayer?.Secret,
            "Cheats" => launch.Singleplayer?.AllowCheats,
            "GameMode" => launch.Singleplayer?.GameMode,
            "ParentPid" => launch.ParentPid,
            "MaxRegistrations" => launch.Accounts.MaxRegistrationsPerAddress,
            "Owners" => launch.Accounts.Owners,
            _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, "unknown setting"),
        };
        return Convert.ToString(value, CultureInfo.InvariantCulture)!;
    }
}
