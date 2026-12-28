// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.Versioning;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Economy.Rules;
using Nalix.Environment.Random;

namespace Carbon.Desktop.Networking.Singleplayer;

/// <summary>
/// Builds <see cref="ProcessStartInfo"/>, loopback secrets, Unix execute permissions, and launch failure logs
/// for the singleplayer <c>Carbon.Host</c> sidecar (SRP / ADR-064).
/// </summary>
internal static class LocalHostLaunchOptions
{
    internal static (string BinaryPath, string WorkingDirectory) PrepareBinary(string? configuredPath)
    {
        string hostBinary = LocalHostLocator.ResolveHostBinary(configuredPath, AppContext.BaseDirectory)
            ?? throw new FileNotFoundException("Local server host binary could not be located.");

        if (!OperatingSystem.IsWindows())
        {
            EnsureUnixExecutePermission(hostBinary);
        }

        string workingDir = LocalHostLocator.ResolveWorkingDirectory(AppContext.BaseDirectory, hostBinary);
        return (hostBinary, workingDir);
    }

    internal static (ProcessStartInfo StartInfo, ushort TcpPort, ushort UdpPort, string Secret) CreateStartInfo(
        string hostBinary,
        string workingDir,
        LocalWorldEntry world,
        string? modsDirectory = null)
    {
        (ushort tcpPort, ushort udpPort) = LoopbackPortAllocator.AllocatePortPair(LocalWorld.PreferredPort);
        string secret = Convert.ToHexString(Csprng.GetBytes(32));

        ProcessStartInfo startInfo = new()
        {
            FileName = hostBinary,
            WorkingDirectory = workingDir,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        startInfo.ArgumentList.Add("--singleplayer");
        startInfo.ArgumentList.Add("--parent-pid");
        startInfo.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));

        startInfo.Environment["CARBON_SINGLEPLAYER"] = "1";
        startInfo.Environment["CARBON_SINGLEPLAYER_SECRET"] = secret;
        startInfo.Environment["CARBON_SINGLEPLAYER_WORLD_NAME"] = world.Name;
        _ = startInfo.Environment.Remove("CARBON_SINGLEPLAYER_CALL_TO");
        startInfo.Environment["CARBON_PARENT_PID"] = Environment.ProcessId.ToString(CultureInfo.InvariantCulture);
        startInfo.Environment["CARBON_DB_PROVIDER"] = "sqlite";
        startInfo.Environment["CARBON_DB_CONNECTION"] = string.Join(' ', "data", $"source={world.DatabasePath}");
        startInfo.Environment["CARBON_WORLD_SEED"] = world.Seed.ToString(CultureInfo.InvariantCulture);
        startInfo.Environment["CARBON_TCP_PORT"] = tcpPort.ToString(CultureInfo.InvariantCulture);
        startInfo.Environment["CARBON_UDP_PORT"] = udpPort.ToString(CultureInfo.InvariantCulture);
        startInfo.Environment["CARBON_WS_PORT"] = "0";
        startInfo.Environment["CARBON_CONFIG_HOT_RELOAD"] = "0";
        if (!string.IsNullOrWhiteSpace(modsDirectory))
        {
            startInfo.Environment["CARBON_MODS_DIR"] = modsDirectory;
        }
        else
        {
            _ = startInfo.Environment.Remove("CARBON_MODS_DIR");
        }
        // Where the host says that the owner's one life ended, for the list of worlds (ADR-202 D12).
        if (world.Rules.IsOneLife)
        {
            startInfo.Environment["CARBON_SINGLEPLAYER_END_FILE"] = Path.Combine(world.WorldDirectory, LocalWorldEnd.FileName);
        }
        else
        {
            _ = startInfo.Environment.Remove("CARBON_SINGLEPLAYER_END_FILE");
        }

        if (world.AllowCheats)
        {
            startInfo.Environment["CARBON_SINGLEPLAYER_ALLOW_CHEATS"] = "1";
        }
        else
        {
            _ = startInfo.Environment.Remove("CARBON_SINGLEPLAYER_ALLOW_CHEATS");
        }

        // Every one is set, so that nothing the client itself was started with reaches the world.
        foreach ((string key, string value) in WorldRulesCodec.Write(world.Rules))
        {
            startInfo.Environment["CARBON_SINGLEPLAYER_" + key.ToUpperInvariant()] = value;
        }

        startInfo.Environment["CARBON_SINGLEPLAYER_DEFAULT_GAMEMODE"] =
            world.DefaultGameMode == Carbon.Contracts.Common.Sidecar.GameMode.Creative ? "creative" : "survival";

        return (startInfo, tcpPort, udpPort, secret);
    }

    internal static void TryWriteLaunchLog(
        string worldDirectory,
        int attempt,
        string hostBinary,
        string workingDirectory,
        ushort tcpPort,
        ushort udpPort,
        Exception ex,
        List<string> stdoutTail,
        List<string> stderrTail)
    {
        try
        {
            string detail = LocalHostReadinessProbe.FormatFailureDetail(stderrTail, stdoutTail);
            File.AppendAllText(
                Path.Combine(worldDirectory, "host-launch.log"),
                $"[{DateTimeOffset.UtcNow:O}] attempt={attempt} binary=\"{hostBinary}\" cwd=\"{workingDirectory}\" ports={tcpPort}/{udpPort} error=\"{ex.GetType().Name}: {ex.Message}\"{Environment.NewLine}" +
                (string.IsNullOrEmpty(detail) ? string.Empty : detail + Environment.NewLine));
        }
        catch (Exception logEx) when (logEx is IOException or UnauthorizedAccessException)
        {
        }
    }

    [UnsupportedOSPlatform("windows")]
    private static void EnsureUnixExecutePermission(string path)
    {
        try
        {
            UnixFileMode mode = File.GetUnixFileMode(path);
            if ((mode & UnixFileMode.UserExecute) == 0)
            {
                File.SetUnixFileMode(path, mode | UnixFileMode.UserExecute);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Fall through so Process.Start reports any real execution failure.
        }
    }
}
