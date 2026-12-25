// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.LoadBots;

/// <summary>Starts the host and the bots, plays them for the set time and collects what happened.</summary>
internal static class LoadRun
{
    private const double FrameSeconds = 1d / 30d;

    /// <summary>
    /// Sign-ins the bots start per second, first joins and reconnects together. The server's request limits are per
    /// connection and do not bound this; password hashing does, at about 0.4 s a sign-in on half the processors. Four a
    /// second keeps that queue short on four processors.
    /// </summary>
    private const int JoinsPerSecond = 4;

    public static async Task<RunResult> RunAsync(LoadBotsOptions options, TextWriter log, CancellationToken ct)
    {
        string directory = Directory.CreateTempSubdirectory("carbon-load-").FullName;
        // Account names are unique per run, so a second run against the same server still registers.
        string run = Guid.NewGuid().ToString("N")[..6];

        HostProcess? started = null;
        if (options.TcpPort is null)
        {
            started = await HostProcess.StartAsync(directory, options.WarmupSeconds, ct).ConfigureAwait(false);
        }

        using HostProcess? host = started;
        ushort port = options.TcpPort ?? host!.TcpPort;
        await log.WriteLineAsync($"{options.Bots} bots against {options.Host}:{port} for {options.Seconds} s. Working files: {directory}").ConfigureAwait(false);

        BotTally tally = new();
        SignInPacer pacer = new(TimeSpan.FromSeconds(1d / JoinsPerSecond), TimeProvider.System);
        JoinGate? gate = options.JoinTogether ? new JoinGate(options.Bots) : null;
        List<Bot> bots = new(options.Bots);
        List<MemorySample> memory = [];
        Stopwatch clock = Stopwatch.StartNew();
        double frameAt = 0d;
        double sampleAt = 0d;
        double reportAt = 30d;
        using (PeriodicTimer timer = new(TimeSpan.FromSeconds(FrameSeconds)))
        {
            while (clock.Elapsed.TotalSeconds < options.Seconds && host is not { HasExited: true } &&
                   await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                double now = clock.Elapsed.TotalSeconds;
                double dt = Math.Min(0.25d, now - frameAt);
                frameAt = now;

                while (bots.Count < options.Bots && bots.Count <= now * JoinsPerSecond)
                {
                    int index = bots.Count;
                    Bot bot = new(index, $"bot{run}{index}", options.Host, port, Path.Combine(directory, $"bot{index}"), options.ReconnectSeconds, tally, pacer, gate);
                    bots.Add(bot);
                    bot.Join(ct);
                }

                foreach (Bot bot in bots)
                {
                    bot.Frame(dt, ct);
                }

                if (host is not null && now >= sampleAt)
                {
                    sampleAt = now + 1d;
                    memory.Add(new MemorySample(now, host.ResidentBytes()));
                }

                if (now >= reportAt)
                {
                    reportAt += 30d;
                    await log.WriteLineAsync(
                        $"{now,5:F0} s: entries {tally.Entries}, disconnects {tally.UnexpectedDisconnects}, host {(host?.ResidentBytes() ?? 0L) / 1048576} MiB").ConfigureAwait(false);
                }
            }
        }

        double elapsed = clock.Elapsed.TotalSeconds;
        bool hostDied = host is { HasExited: true };
        // A join still under way is let finish, within its deadline: one cut off half way would look like a disconnect.
        await Task.WhenAll(bots.ConvertAll(static bot => bot.DisposeAsync().AsTask())).ConfigureAwait(false);

        HostReport? report = null;
        if (host is not null)
        {
            // Gives the server a moment to see the last sign-outs before it counts them.
            await Task.Delay(TimeSpan.FromSeconds(1), ct).ConfigureAwait(false);
            report = await host.StopAsync().ConfigureAwait(false);
            if (hostDied)
            {
                await log.WriteLineAsync(host.Tail()).ConfigureAwait(false);
            }
        }

        int errors = host?.Errors ?? 0;
        host?.Dispose();
        RunResult result = new(
            options,
            elapsed,
            tally,
            MemoryGrowth.Measure(memory, options.WarmupSeconds, elapsed),
            report,
            errors,
            hostDied);

        // A failed run keeps its world and host.log to look at.
        if (result.Failures().Count == 0)
        {
            Directory.Delete(directory, recursive: true);
        }

        return result;
    }
}
