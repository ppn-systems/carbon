// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Carbon.Primitives.Time;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Primitives.Tests.Time;

/// <summary>Each duration the server counts in ticks, at tick rates 20, 30 and 60 with the seconds shipped for it.</summary>
public sealed class SimulationTicksRecordingTests
{
    private static readonly Product[] s_products =
    [
        new("status effect length (at least 1)", [0.5f, 2f, 3f, 5f, 6f, 8f, 10f, 180f, 600f, 900f, 3600f], (s, rate) => System.Math.Max(1U, (uint)SimulationTicks.Nearest(s, rate))),
        new("monster arrival", [0.6f, 2f], (s, rate) => (uint)SimulationTicks.Nearest(s, rate)),
        new("pet dash", [1.5f, 2f, 6f], (s, rate) => SimulationTicks.CutOff(s, rate)),
        new("fishing wait", [4f, 5f, 6f, 8f, 10f, 12f], (s, rate) => (ulong)SimulationTicks.RoundedUp(s, rate)),
        new("fishing reel window", [1.5f], (s, rate) => (ulong)SimulationTicks.Nearest(s, rate)),
        new("smelting (1 to 65535)", [4f, 5f, 8f, 12f, 14f, 18f, 24f, 32f], (s, rate) => (ulong)System.Math.Clamp((int)SimulationTicks.Nearest(s, rate), 1, ushort.MaxValue)),
        new("prop regrowth and tree growth", [10f, 45f], (s, rate) => (ulong)SimulationTicks.Nearest(s, System.Math.Max(1, (int)rate))),
        new("eating (at least 1)", [1.5f, 2f, 3f, 4f, 5f, 6f], (s, rate) => (ulong)System.Math.Max(1, (int)MathF.Ceiling(SimulationTicks.Unrounded(s, rate) - 0.001f))),
        new("wait after a consumable (at least 15)", [0.75f, 1f, 1.5f], (s, rate) => (ulong)System.Math.Max(15, (int)SimulationTicks.Nearest(s, rate))),
        new("firework pause", [3f], (s, rate) => (uint)SimulationTicks.RoundedUp(s, rate)),
        new("pet bite", [2f], (s, rate) => SimulationTicks.CutOff(s, rate)),
        new("spawn protection", [3f, 5f, 10f], (s, rate) => SimulationTicks.CutOff(s, rate)),
        new("skill cooldown and cast lock (at least 1)", [0.45f, 0.5f, 0.55f, 0.6f, 0.65f, 0.85f, 0.95f, 1f, 12f, 14f, 16f, 18f, 20f, 22f, 24f, 26f, 30f, 32f, 35f, 36f, 38f, 45f, 55f], (s, rate) => (uint)System.Math.Max(1, SimulationTicks.RoundedUp(s, rate))),
        new("held attack window", [0.45f], (s, rate) => (uint)SimulationTicks.RoundedUp(s, rate)),
        new("shot lifetime (at least 12)", [0.3f, 0.5f, 0.8f, 1.25f], (s, rate) => (uint)System.Math.Max(12, SimulationTicks.RoundedUp(s, rate))),
        new("dig", [3f], (s, rate) => (ulong)SimulationTicks.RoundedUp(s, rate)),
        new("storm strike and warning", [1.5f, 22.5f, 45f, 67.5f], (s, rate) => (ulong)SimulationTicks.RoundedUp(s, rate)),
        new("trade countdown", [3f], (s, rate) => (ulong)SimulationTicks.RoundedUp(s, rate)),
        new("guard away", [300f], (s, rate) => SimulationTicks.CutOff(s, rate)),
        new("site study", [2f], (s, rate) => SimulationTicks.CutOff(s, rate)),
        new("kill loot lifetime and protection", [60f, 120f, 180f, 300f], (s, rate) => SimulationTicks.Whole((ulong)s, rate)),
        new("guild war phases, capture, flag points and war table", [5f, 8f, 10f, 30f, 60f, 120f, 600f, 900f], (s, rate) => SimulationTicks.Whole((ulong)s, rate)),
        new("arena world table", [1f, 3f, 4f, 10f, 30f, 60f, 180f, 900f], (s, rate) => SimulationTicks.Whole((ulong)s, rate)),
        new("duel invite, countdown, fight and return", [3f, 5f, 10f, 30f, 300f], (s, rate) => SimulationTicks.Whole((ulong)s, rate)),
        new("request window and decline cooldown", [10f, 30f, 60f], (s, rate) => SimulationTicks.Whole((ulong)s, rate)),
        new("trade request timeout", [15f, 30f], (s, rate) => SimulationTicks.Whole((ulong)s, rate)),
        new("raid cooldown", [7200f], (s, rate) => SimulationTicks.Whole((ulong)s, rate)),
        new("pet memory, distraction and prospect", [2f, 3f, 6f, 15f], (s, rate) => SimulationTicks.Whole((ulong)s, rate)),
        new("linger", [10f], (s, rate) => SimulationTicks.Whole((ulong)s, rate)),
        new("chunk log pause, tick samples and flush", [10f, 60f], (s, rate) => SimulationTicks.Whole((ulong)s, rate)),
        new("rift run, break and stage", [3f, 900f], (s, rate) => SimulationTicks.Whole((ulong)s, rate)),
        new("villager rest", [5f, 12f], (s, rate) => SimulationTicks.Whole((ulong)s, rate)),
        new("world boss phase", [30f, 600f, 1200f], (s, rate) => SimulationTicks.Whole((ulong)s, rate)),
        new("gameplay entropy epoch", [600f], (s, rate) => SimulationTicks.Whole((ulong)s, rate)),
        new("world clock wound on", [2.5f, 100f, 599.975f], (s, rate) => (ulong)SimulationTicks.Nearest((double)s, rate)),
        new("cooldown left (with its tolerance)", [2.5f, 100f, 599.975f], (s, rate) => (ulong)System.Math.Ceiling(SimulationTicks.Unrounded((double)s, rate) - 0.001d)),
    ];

    [Fact]
    public void Products_AtEachRate_AreAsRecorded()
    {
        List<string> actual = [];
        foreach (Product product in s_products)
        {
            foreach (float seconds in product.Seconds)
            {
                Func<float, ushort, ulong> ticks = product.Ticks;
                string told = seconds.ToString(CultureInfo.InvariantCulture);
                actual.Add($"{product.Name}, {told} s => {ticks(seconds, 20)} / {ticks(seconds, 30)} / {ticks(seconds, 60)}");
            }
        }

        string recording = Path.Combine(RepositoryPaths.Root, "tests", "engine", "Carbon.Primitives.Tests", "Recordings", "ticks.txt");
        actual.Should().Equal(File.ReadAllLines(recording));
    }

    private sealed record Product(string Name, float[] Seconds, Func<float, ushort, ulong> Ticks);
}
