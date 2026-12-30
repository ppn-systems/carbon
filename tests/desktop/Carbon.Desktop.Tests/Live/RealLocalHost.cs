// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Carbon.Testing;

namespace Carbon.Desktop.Tests.Live;

/// <summary>The <c>Carbon.Host</c> process of a local world, as the client starts it, over a directory of the test.</summary>
internal static class RealLocalHost
{
    /// <summary>
    /// Starts a host whose database, keys and settings are in <paramref name="directory"/>. Its standard error is read and
    /// dropped; the caller reads its standard output.
    /// </summary>
    public static Process Start(string directory, ushort port, string secret, string mode, string worldName = "", int? callPort = null)
    {
        ProcessStartInfo start = new()
        {
            FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet",
            WorkingDirectory = directory,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Carbon.Host.dll"));
        start.ArgumentList.Add(mode);

        // Nalix keeps server.ini and its keys under the user profile.
        start.Environment["NALIX_CONFIG_PATH"] = Path.Combine(directory, "server.ini");
        start.Environment["HOME"] = directory;
        start.Environment["USERPROFILE"] = directory;
        start.Environment["APPDATA"] = directory;
        start.Environment["LOCALAPPDATA"] = directory;
        start.Environment["XDG_CONFIG_HOME"] = directory;
        start.Environment["XDG_DATA_HOME"] = directory;
        start.Environment["CARBON_SINGLEPLAYER"] = "1";
        start.Environment["CARBON_SINGLEPLAYER_SECRET"] = secret;
        start.Environment["CARBON_DB_DIR"] = Path.Combine(directory, "db");
        start.Environment["CARBON_CONFIG_DIR"] = RepositoryPaths.ConfigDirectory;
        start.Environment["CARBON_TCP_PORT"] = port.ToString(CultureInfo.InvariantCulture);
        start.Environment["CARBON_UDP_PORT"] = LiveServer.FreeUdpPort().ToString(CultureInfo.InvariantCulture);
        start.Environment["CARBON_WS_PORT"] = "0";

        // ADR-203 D10: no test broadcasts. An open world calls a port of this machine, the test's own when it listens.
        start.Environment["CARBON_SINGLEPLAYER_WORLD_NAME"] = worldName;
        start.Environment["CARBON_SINGLEPLAYER_CALL_TO"] =
            "127.0.0.1:" + (callPort ?? LiveServer.FreeUdpPort()).ToString(CultureInfo.InvariantCulture);

        Process host = Process.Start(start)!;
        host.ErrorDataReceived += static (_, _) => { };
        host.BeginErrorReadLine();
        return host;
    }
}
