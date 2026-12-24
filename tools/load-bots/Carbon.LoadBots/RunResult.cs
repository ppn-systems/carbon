// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Carbon.LoadBots;

/// <summary>Everything a run measured, the report it prints and whether it passed.</summary>
internal sealed record RunResult(
    LoadBotsOptions Options,
    double ElapsedSeconds,
    BotTally Tally,
    MemoryGrowth? Memory,
    HostReport? Host,
    int HostErrors,
    bool HostDied)
{
    /// <summary>
    /// Sessions that ended without the tool ending them: what the bots noticed, or the connections the server saw close
    /// beyond the ones the tool closed, whichever is more.
    /// </summary>
    /// <remarks>
    /// A failed sign-in may have lost its connection by itself, and fails the run anyway; one the tool could still close
    /// is counted with the tool's own closes.
    /// </remarks>
    public int UnexpectedDisconnects => Math.Max(
        this.Tally.UnexpectedDisconnects,
        this.Host is { } host ? host.ClosedSessions - this.Tally.ClosedByTool - this.Tally.FailedOnClosedConnections : 0);

    /// <summary>Why the run failed; empty when it passed.</summary>
    public IReadOnlyList<string> Failures()
    {
        List<string> failures = [];
        if (this.HostDied)
        {
            failures.Add("the host stopped during the run");
        }

        if (this.UnexpectedDisconnects > 0)
        {
            failures.Add($"{this.UnexpectedDisconnects} unexpected disconnect(s)");
        }

        if (this.Memory is { IsOverLimit: true } memory)
        {
            failures.Add(string.Create(CultureInfo.InvariantCulture, $"server memory grew {memory.Ratio:P0} after warm-up (limit {MemoryGrowth.Limit:P0})"));
        }

        if (this.Tally.FailedSignIns > 0)
        {
            failures.Add($"{this.Tally.FailedSignIns} sign-in(s) failed");
        }

        // A run that did not do its work proves nothing about the server.
        if (this.Tally.BotsEntered < this.Options.Bots)
        {
            failures.Add($"only {this.Tally.BotsEntered} of {this.Options.Bots} bots entered the world");
        }

        if (this.Options.TcpPort is null && this.Host is null)
        {
            failures.Add("the host reported nothing");
        }

        if (this.Options.TcpPort is null && this.Memory is null)
        {
            failures.Add("no memory reading after warm-up");
        }

        return failures;
    }

    public string Format()
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        StringBuilder text = new();
        _ = text.AppendLine(culture, $"bots {this.Options.Bots}, {this.ElapsedSeconds:F0} s, warm-up {this.Options.WarmupSeconds} s");
        _ = text.AppendLine(culture, $"registered {this.Tally.Registered}, entries {this.Tally.Entries}, reconnects {this.Tally.Reconnects}, failed sign-ins {this.Tally.FailedSignIns}");
        _ = text.AppendLine(culture, $"attacks sent {this.Tally.Attacks}, chats sent {this.Tally.ChatsSent}, chats heard {this.Tally.ChatsHeard}, bots that saw others walk {this.Tally.BotsThatSawWalking}");
        if (this.Host is { } host)
        {
            TickTimes ticks = host.Ticks;
            double perBotSecond = this.Options.Bots * this.ElapsedSeconds;
            _ = text.AppendLine(culture, $"tick ms: p50 {ticks.P50:F2}, p99 {ticks.P99:F2}, max {ticks.Max:F2}; {ticks.Overruns} of {ticks.Count} over budget; {ticks.PerSecond:F1} ticks/s");
            _ = text.AppendLine(culture, $"bytes per client: sent to it {host.BytesSent / this.Options.Bots / 1024} KiB ({host.BytesSent / perBotSecond / 1024d:F2} KiB/s), received from it {host.BytesReceived / this.Options.Bots / 1024} KiB ({host.BytesReceived / perBotSecond / 1024d:F2} KiB/s)");
        }
        else
        {
            _ = text.AppendLine("tick times and bytes: not measured (no host of its own)");
        }

        _ = this.Memory is { } memory
            ? text.AppendLine(culture, $"server memory after warm-up: {memory.BaselineBytes / 1048576} MiB to {memory.FinalBytes / 1048576} MiB ({memory.Ratio:+0.0%;-0.0%;0.0%})")
            : text.AppendLine("server memory: not measured");
        _ = text.AppendLine(culture, $"unexpected disconnects {this.UnexpectedDisconnects}, host error lines {this.HostErrors}");
        _ = text.AppendLine(culture, $"refusals and warnings {this.Tally.Refusals.Values.Sum()}");
        foreach ((string refusal, int count) in this.Tally.Refusals.OrderByDescending(r => r.Value).Take(10))
        {
            _ = text.AppendLine(culture, $"  {count} x {refusal}");
        }

        IReadOnlyList<string> failures = this.Failures();
        _ = text.Append(failures.Count == 0 ? "PASS" : "FAIL: " + string.Join("; ", failures));
        return text.ToString();
    }
}
