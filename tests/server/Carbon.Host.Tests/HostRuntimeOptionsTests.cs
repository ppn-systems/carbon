// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Configuration;
using FluentAssertions;
using Nalix.Codec.Options;
using Nalix.Environment.Configuration;
using Nalix.Environment.Configuration.Binding;
using Nalix.Environment.IO;
using Nalix.Environment.Options;
using Nalix.Network.Options;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>How the host reads its database, runtime, and Nalix INI settings (audit SEC-4, ADR-026).</summary>
public sealed class HostRuntimeOptionsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FromEnvironment_PostgresWithoutAConnectionString_FailsFastNamingTheVariable(string? connection)
    {
        // There are no built-in Postgres credentials: the boot fails with a message that says what to set.
        Func<string, string?> env = connection is null
            ? Env(("CARBON_DB_PROVIDER", "postgres"))
            : Env(("CARBON_DB_PROVIDER", "postgres"), ("CARBON_DB_CONNECTION", connection));

        Action read = () => HostRuntimeOptions.FromEnvironment(env);

        read.Should().Throw<InvalidOperationException>().WithMessage("*CARBON_DB_CONNECTION*no default*")
            .Which.Message.Should().NotContain("Password");
    }

    [Fact]
    public void FromEnvironment_PostgresWithAConnectionString_UsesIt()
    {
        const string connection = "Host=db;Port=5432;Database=carbon;Username=svc;Password=from-the-secret-store";
        HostRuntimeOptions options = HostRuntimeOptions.FromEnvironment(Env(("CARBON_DB_PROVIDER", "postgres"), ("CARBON_DB_CONNECTION", connection)));

        options.Provider.Should().Be(DatabaseProvider.Postgres);
        options.ConnectionString.Should().Be(connection);
    }

    [Fact]
    public void FromEnvironment_NoProvider_UsesTheLocalSqliteFile()
    {
        HostRuntimeOptions options = HostRuntimeOptions.FromEnvironment(Env());

        options.Provider.Should().Be(DatabaseProvider.Sqlite);
        options.ConnectionString.Should().Be("Data Source=carbon_world.db");
    }

    [Theory]
    [InlineData("CARBON_WORLD_SEED", "13O7")]
    [InlineData("CARBON_WORLD_SEED", "-1")]
    [InlineData("CARBON_WORLD_SEED", "18446744073709551616")]
    [InlineData("CARBON_TCP_PORT", "0")]
    [InlineData("CARBON_TCP_PORT", "65536")]
    [InlineData("CARBON_UDP_PORT", "57208/udp")]
    [InlineData("CARBON_WS_PORT", "off")]
    [InlineData("CARBON_GAMEPLAY_EPOCH_SECONDS", "0")]
    [InlineData("CARBON_PARENT_PID", "abc")]
    public void FromEnvironment_MalformedNumber_FailsFastNamingTheVariable(string variable, string value)
    {
        Action read = () => HostRuntimeOptions.FromEnvironment(Env((variable, value)));

        read.Should().Throw<InvalidOperationException>().WithMessage($"{variable} must be a whole number*'{value}'*");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void FromEnvironment_BlankNumbers_KeepTheDefaults(string blank)
    {
        HostRuntimeOptions options = HostRuntimeOptions.FromEnvironment(Env(
            ("CARBON_WORLD_SEED", blank), ("CARBON_UDP_PORT", blank)));

        options.WorldSeed.Should().Be(1337UL);
        options.UdpPort.Should().Be(57208);
    }

    [Fact]
    public void FromEnvironment_NumbersAtTheirLimits_AreTaken()
    {
        HostRuntimeOptions options = HostRuntimeOptions.FromEnvironment(Env(
            ("CARBON_WORLD_SEED", "18446744073709551615"), ("CARBON_WS_PORT", "0")));

        options.WorldSeed.Should().Be(ulong.MaxValue);
        options.EnableWebSocket.Should().BeFalse("port 0 turns the listener off");
    }

    [Theory]
    [InlineData("20")]
    [InlineData("60")]
    [InlineData("30Hz")]
    public void FromEnvironment_AnotherTickRate_StopsTheStartAndSaysWhy(string rate)
    {
        Action read = () => HostRuntimeOptions.FromEnvironment(Env(("CARBON_TICK_RATE", rate)));

        read.Should().Throw<InvalidOperationException>().WithMessage("CARBON_TICK_RATE is no longer a setting*30 ticks a second*");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" 30 ")]
    public void FromEnvironment_NoOtherTickRate_Starts(string rate)
    {
        Action read = () => HostRuntimeOptions.FromEnvironment(Env(("CARBON_TICK_RATE", rate)));

        read.Should().NotThrow();
    }

    [Theory]
    [InlineData("mysql")]
    [InlineData("secret-provider")]
    [InlineData("banana")]
    public void FromEnvironment_InvalidDbProvider_FailsFastWithoutEchoingValue(string invalidProvider)
    {
        Action read = () => HostRuntimeOptions.FromEnvironment(Env(("CARBON_DB_PROVIDER", invalidProvider)));

        read.Should().Throw<InvalidOperationException>()
            .WithMessage("*CARBON_DB_PROVIDER*")
            .Which.Message.Should().NotContain(invalidProvider);
    }

    [Fact]
    public void FromEnvironment_SqliteProviderCaseInsensitive_UsesSqlite()
    {
        HostRuntimeOptions options = HostRuntimeOptions.FromEnvironment(Env(("CARBON_DB_PROVIDER", " Sqlite ")));

        options.Provider.Should().Be(DatabaseProvider.Sqlite);
        options.ConnectionString.Should().Be("Data Source=carbon_world.db");
    }

    [Fact]
    public void FromIni_ReadsAllRuntimeFieldsAndSkipsIgnoredSecrets()
    {
        string tempDir = CreateTempDirectory();
        string tempConfigPath = Path.Combine(Directories.ConfigurationDirectory, $"ignored-check-{Guid.NewGuid():N}.ini");
        try
        {
            string iniPath = Path.Combine(tempDir, "runtime.ini");
            const string pgConn = "Host=pg;Port=5432;Database=carbon;Username=svc;Password=test";
            File.WriteAllText(
                iniPath,
                $"""
                [HostRuntime]
                Provider = Postgres
                ConnectionString = {pgConn}
                WorldSeed = 9876543210
                TileSize = 16
                Frequency = 0.0015
                UdpPort = 60008
                EnableWebSocket = False
                ConfigDirectory = /srv/cfg
                ConfigHotReload = False
                GameplayEpochSeconds = 900
                """);

            using IniConfig ini = new(iniPath);
            HostRuntimeOptions options = HostRuntimeOptions.FromIni(ini);

            options.Provider.Should().Be(DatabaseProvider.Postgres);
            options.ConnectionString.Should().Be(pgConn);
            options.WorldSeed.Should().Be(9876543210UL);
            options.TileSize.Should().Be(16f);
            options.Frequency.Should().Be(0.0015f);
            options.UdpPort.Should().Be(60008);
            options.EnableWebSocket.Should().BeFalse();
            options.ConfigDirectory.Should().Be("/srv/cfg");
            options.ConfigHotReload.Should().BeFalse();
            options.GameplayEpochSeconds.Should().Be(900);
            options.TcpPort.Should().BeNull();
            options.WebSocketHost.Should().BeNull();
            options.WebSocketPort.Should().BeNull();
            options.WebSocketPath.Should().BeNull();

            _ = Directory.CreateDirectory(Directories.ConfigurationDirectory);
            using ConfigurationManager manager = new();
            manager.SetConfigFilePath(tempConfigPath, autoReload: false);
            _ = manager.Get<HostRuntimeOptions>();
            manager.Flush();

            string emittedIni = File.ReadAllText(tempConfigPath);
            emittedIni.Should().NotContain("GameplaySecret");
            emittedIni.Should().NotContain("GameplayBootSalt");
            emittedIni.Should().NotContain("DebugOverrides");
            emittedIni.Should().NotContain("TcpPort");
            emittedIni.Should().NotContain("WebSocketHost");
            emittedIni.Should().NotContain("WebSocketPort");
            emittedIni.Should().NotContain("WebSocketPath");
        }
        finally
        {
            DeleteIfExists(tempConfigPath);
            DeleteDirectoryIfExists(tempDir);
        }
    }

    [Fact]
    public void FromIni_WithCarbonEnvOverrides_OverridesOnlySetVariablesAndPreservesIni()
    {
        string tempDir = CreateTempDirectory();
        try
        {
            string iniPath = Path.Combine(tempDir, "override.ini");
            File.WriteAllText(
                iniPath,
                """
                [HostRuntime]
                WorldSeed = 4242
                UdpPort = 60010
                GameplayEpochSeconds = 900
                """);

            using IniConfig ini = new(iniPath);
            HostRuntimeOptions options = HostRuntimeOptions.FromIni(
                ini,
                Env(("CARBON_TCP_PORT", "59001")));

            options.TcpPort.Should().Be(59001);
            options.WorldSeed.Should().Be(4242UL);
            options.UdpPort.Should().Be(60010);
            options.GameplayEpochSeconds.Should().Be(900);
        }
        finally
        {
            DeleteDirectoryIfExists(tempDir);
        }
    }

    [Fact]
    public void MaxRegistrationsPerAddress_IniThenEnvironment_OverridesTheDefaultAndRefusesANegative()
    {
        string tempDir = CreateTempDirectory();
        try
        {
            string iniPath = Path.Combine(tempDir, "registrations.ini");
            File.WriteAllText(iniPath, "[HostRuntime]\nMaxRegistrationsPerAddress = 40\n");

            using IniConfig ini = new(iniPath);

            new HostRuntimeOptions().MaxRegistrationsPerAddress.Should().Be(5);
            HostRuntimeOptions.FromIni(ini).MaxRegistrationsPerAddress.Should().Be(40);
            HostRuntimeOptions.FromIni(ini, Env(("CARBON_MAX_REGISTRATIONS_PER_ADDRESS", "0"))).MaxRegistrationsPerAddress
                .Should().Be(0);
            Action negative = () => HostRuntimeOptions.FromIni(ini, Env(("CARBON_MAX_REGISTRATIONS_PER_ADDRESS", "-1")));
            negative.Should().Throw<InvalidOperationException>().WithMessage("*CARBON_MAX_REGISTRATIONS_PER_ADDRESS*");
            File.WriteAllText(iniPath, "[HostRuntime]\nMaxRegistrationsPerAddress = -1\n");
            using IniConfig broken = new(iniPath);
            Action fromFile = () => HostRuntimeOptions.FromIni(broken);
            fromFile.Should().Throw<InvalidOperationException>().WithMessage("*MaxRegistrationsPerAddress*");
        }
        finally
        {
            DeleteDirectoryIfExists(tempDir);
        }
    }

    [Fact]
    public void FromIni_SqliteDefaultWithPostgresEnvOnly_FailsFastSec4()
    {
        string tempDir = CreateTempDirectory();
        try
        {
            string iniPath = Path.Combine(tempDir, "sec4.ini");
            File.WriteAllText(
                iniPath,
                """
                [HostRuntime]
                Provider = Sqlite
                ConnectionString = Data Source=carbon_world.db
                """);

            using IniConfig ini = new(iniPath);
            Action read = () => HostRuntimeOptions.FromIni(ini, Env(("CARBON_DB_PROVIDER", "postgres")));

            read.Should().Throw<InvalidOperationException>()
                .WithMessage("*CARBON_DB_CONNECTION*no default*");
        }
        finally
        {
            DeleteDirectoryIfExists(tempDir);
        }
    }

    [Fact]
    public void SeedDefaultNetworkOptions_FirstRunWritesCarbonDefaults_AndDoesNotOverwriteOperatorEdits()
    {
        string tempPath = Path.Combine(Directories.ConfigurationDirectory, $"seed-defaults-{Guid.NewGuid():N}.ini");
        try
        {
            _ = Directory.CreateDirectory(Directories.ConfigurationDirectory);
            // Simulate Nalix.Hosting.Bootstrap.Initialize() having already created server.ini with [Hosting] on first load.
            File.WriteAllText(tempPath, "[Hosting]\nDisableStartupBanner = False\n");

            using (ConfigurationManager firstRun = new())
            {
                firstRun.SetConfigFilePath(tempPath, autoReload: false);
                Startup.SeedDefaultNetworkOptions(firstRun);

                File.ReadAllText(tempPath).Should().Contain("[HostRuntime]");
                firstRun.Get<ConnectionHubOptions>().IsEnableLatency.Should().BeFalse();

                NetworkSocketOptions socket = firstRun.Get<NetworkSocketOptions>();
                socket.Port.Should().Be(57207);
                socket.NoDelay.Should().BeTrue();
                socket.KeepAlive.Should().BeTrue();
                socket.MaxParallel.Should().Be(4);

                DatagramOptions datagram = firstRun.Get<DatagramOptions>();
                datagram.MaxSessions.Should().Be(2000);
                datagram.TicketLifetimeSeconds.Should().Be(30);
                datagram.ReceiveWorkers.Should().Be(2);

                DatagramEngineOptions datagramEngine = firstRun.Get<DatagramEngineOptions>();
                datagramEngine.ChannelCount.Should().Be(8);
                datagramEngine.IdleTimeoutMs.Should().Be(60_000);
                datagramEngine.UnreliableExpiryMs.Should().Be(100);

                ConnectionGuardOptions guard = firstRun.Get<ConnectionGuardOptions>();
                guard.MaxConnections.Should().Be(2000);
                guard.MaxPacketPerSecond.Should().Be(240);
                guard.MaxErrorThreshold.Should().Be(50);
                guard.EnableProgressiveBanning.Should().BeTrue();

                NetworkWebSocketOptions ws = firstRun.Get<NetworkWebSocketOptions>();
                ws.Host.Should().Be("localhost");
                ws.Port.Should().Be(57206);
                ws.Path.Should().Be("/ws/");
                ws.MaxMessageSize.Should().Be(128 * 1024);

                SecurityOptions security = firstRun.Get<SecurityOptions>();
                security.Pbkdf2Iterations.Should().Be(310_000, "passwords are hashed at the count servers have always run with");
            }

            string iniText = File.ReadAllText(tempPath);
            iniText.Should().Contain("[Security]");
            iniText.Should().Contain("Pbkdf2Iterations = 310000");
            iniText.Should().Contain("Pbkdf2Iterations may be raised at any time", "the file says what a change of the count does");

            string[] lines = File.ReadAllLines(tempPath);
            int editedLine = -1;
            int editedSecurityLine = -1;
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].StartsWith("MaxPacketPerSecond", StringComparison.Ordinal))
                {
                    lines[i] = "MaxPacketPerSecond = 500";
                    editedLine = i;
                }
                else if (lines[i].StartsWith("Pbkdf2Iterations", StringComparison.Ordinal))
                {
                    lines[i] = "Pbkdf2Iterations = 25000";
                    editedSecurityLine = i;
                }
            }

            editedLine.Should().BeGreaterThanOrEqualTo(0);
            editedSecurityLine.Should().BeGreaterThanOrEqualTo(0);
            File.WriteAllLines(tempPath, lines);

            using ConfigurationManager secondRun = new();
            secondRun.SetConfigFilePath(tempPath, autoReload: false);
            Startup.SeedDefaultNetworkOptions(secondRun);

            secondRun.Get<ConnectionGuardOptions>().MaxPacketPerSecond.Should().Be(500);
            secondRun.Get<SecurityOptions>().Pbkdf2Iterations.Should().Be(25000);
        }
        finally
        {
            DeleteIfExists(tempPath);
        }
    }

    private static string CreateTempDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-host-cfg-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(path);
        return path;
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private static void DeleteDirectoryIfExists(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private static Func<string, string?> Env(params (string Name, string Value)[] variables)
    {
        Dictionary<string, string> map = [];
        foreach ((string name, string value) in variables)
        {
            map[name] = value;
        }

        return name => map.GetValueOrDefault(name);
    }
}
