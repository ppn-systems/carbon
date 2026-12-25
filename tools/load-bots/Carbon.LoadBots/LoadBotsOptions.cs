// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Servers;
using System;
using System.Globalization;
using System.Net;

namespace Carbon.LoadBots;

/// <summary>What one load run does, read from the command line.</summary>
internal sealed record LoadBotsOptions
{
    public const string Usage =
        "carbon load bots\n" +
        "  --bots <n>                 accounts to play with (default 50)\n" +
        "  --seconds <n>              how long to run (default 300)\n" +
        "  --warmup-seconds <n>       left out of the tick and memory figures (default: a fifth of the run, at least 60)\n" +
        "  --reconnect-seconds <n>    each bot signs out and back in this often; 0 never (default 60)\n" +
        "  --host <address>           server to connect to (default 127.0.0.1)\n" +
        "  --tcp-port <port>          connect to a server that already runs; without it the tool starts its own\n" +
        "  --allow-remote             permit a host that is not this machine\n" +
        "  --shipped-rate-limits      keep the per-address limits, so all bots share one address's budget\n" +
        "  --join-together            each bot waits signed in until all are, then all enter the world at once";

    public int Bots { get; init; } = 50;

    public int Seconds { get; init; } = 300;

    public int WarmupSeconds { get; init; }

    public int ReconnectSeconds { get; init; } = 60;

    public string Host { get; init; } = "127.0.0.1";

    /// <summary>The port of a running server, or <see langword="null"/> to start one.</summary>
    public ushort? TcpPort { get; init; }

    public bool AllowRemote { get; init; }

    /// <summary>Whether the tool's own host keeps the per-address request budget it ships with.</summary>
    public bool ShippedRateLimits { get; init; }

    /// <summary>Whether the first entries of all bots are asked for at the same moment.</summary>
    public bool JoinTogether { get; init; }

    /// <summary>Whether <paramref name="host"/> names this machine. A name is never resolved: only <c>localhost</c> counts.</summary>
    public static bool IsLoopback(string host) =>
        string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
        (IPAddress.TryParse(host, out IPAddress? address) && IPAddress.IsLoopback(address));

    /// <summary>Reads the arguments, or says why the run is refused.</summary>
    public static bool TryParse(ReadOnlySpan<string> args, out LoadBotsOptions options, out string error)
    {
        options = new LoadBotsOptions();
        error = string.Empty;
        for (int i = 0; i < args.Length; i++)
        {
            string name = args[i];
            if (name == "--allow-remote")
            {
                options = options with { AllowRemote = true };
                continue;
            }

            if (name == "--shipped-rate-limits")
            {
                options = options with { ShippedRateLimits = true };
                continue;
            }

            if (name == "--join-together")
            {
                options = options with { JoinTogether = true };
                continue;
            }

            if (i + 1 >= args.Length)
            {
                error = $"'{name}' is unknown or has no value.";
                return false;
            }

            string value = args[++i];
            if (name == "--host")
            {
                options = options with { Host = value };
                continue;
            }

            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number))
            {
                error = $"'{name}' needs a whole number, not '{value}'.";
                return false;
            }

            switch (name)
            {
                case "--bots" when number is > 0 and <= 1000:
                    options = options with { Bots = number };
                    break;
                case "--seconds" when number > 0:
                    options = options with { Seconds = number };
                    break;
                case "--warmup-seconds" when number > 0:
                    options = options with { WarmupSeconds = number };
                    break;
                case "--reconnect-seconds":
                    options = options with { ReconnectSeconds = number };
                    break;
                case "--tcp-port" when number is > 0 and <= ushort.MaxValue:
                    options = options with { TcpPort = (ushort)number };
                    break;
                default:
                    error = $"'{name} {value}' is not an option.";
                    return false;
            }
        }

        if (options.WarmupSeconds == 0)
        {
            options = options with { WarmupSeconds = Math.Max(60, options.Seconds / 5) };
        }

        if (options.WarmupSeconds >= options.Seconds)
        {
            error = $"The warm-up of {options.WarmupSeconds} s leaves nothing to measure in {options.Seconds} s.";
            return false;
        }

        if (!IsLoopback(options.Host))
        {
            if (!options.AllowRemote)
            {
                error = $"'{options.Host}' is not this machine. Load bots only run against loopback unless --allow-remote is given.";
                return false;
            }

            options = options with { TcpPort = options.TcpPort ?? ServerAddress.DefaultPort };
        }

        return true;
    }
}
