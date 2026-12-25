// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Carbon.Prediction.Remote;
using Carbon.Simulation.ECS.Systems;
using FluentAssertions;
using Xunit;

namespace Carbon.Prediction.Tests;

/// <summary>The numbers of <see cref="SnapshotJump"/> stay far above what the shipped configs let a figure do.</summary>
public sealed class SnapshotJumpReachTests
{
    // The server's rate, at which a leap's travel ticks pass.
    private const float TickRate = 30f;

    [Fact]
    public void Speed_IsWellAboveEveryMovementTheShippedConfigsAllow()
    {
        float hasted = Statuses().Max(Multiplier);
        float cap = Read("progression.json").GetProperty("caps").GetProperty("moveSpeed").GetSingle();
        float mount = Items().Max(i => Number(i, "mountSpeed"));
        float running = MovementSystem.SprintSpeed * cap * hasted;
        float riding = MovementSystem.BaseWalkSpeed * mount * hasted;
        float leaping = MonsterAttacks().Where(a => a.GetProperty("kind").GetString() == "Leap")
            .Max(a => Number(a, "maxRange") / Number(a, "travelTicks") * TickRate);
        float pushed = Skills().Max(s => Number(s, "knockbackSpeed"));

        float fastest = new[] { running, riding, leaping, pushed }.Max();

        fastest.Should().BeGreaterThan(MovementSystem.SprintSpeed, "the configs were read");
        SnapshotJump.Speed.Should().BeGreaterThan(fastest * 1.5f);
    }

    [Fact]
    public void LeastDistance_IsWellAboveTheLongestDash()
    {
        float longest = Skills().Where(s => s.GetProperty("effectKind").GetString() == "DashStrike").Max(s => Number(s, "castRange"));

        longest.Should().BeGreaterThan(0f, "the configs were read");
        SnapshotJump.LeastDistance.Should().BeGreaterThan(longest * 1.25f);
    }

    private static JsonElement[] Statuses() => [.. Read("status_effects.json").GetProperty("effects").EnumerateArray()];

    private static JsonElement[] Items() => [.. Read("items.json").GetProperty("items").EnumerateArray()];

    private static JsonElement[] Skills() => [.. Read("skills.json").GetProperty("skills").EnumerateArray()];

    private static JsonElement[] MonsterAttacks() =>
        [.. Read("monsters.json").GetProperty("monsters").EnumerateArray()
            .Where(m => m.TryGetProperty("attacks", out _))
            .SelectMany(m => m.GetProperty("attacks").EnumerateArray())];

    private static float Multiplier(JsonElement status) =>
        status.TryGetProperty("moveSpeedMultiplier", out JsonElement value)
            ? value.GetSingle() + (MathF.Max(0f, Number(status, "moveSpeedMultiplierPerLevel")) * (Number(status, "maxLevel") - 1f))
            : 1f;

    private static float Number(JsonElement owner, string name) =>
        owner.TryGetProperty(name, out JsonElement value) ? value.GetSingle() : 0f;

    private static JsonElement Read(string file)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "resources", "config", file)))
        {
            directory = directory.Parent;
        }

        directory.Should().NotBeNull($"resources/config/{file} ships with the repository");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory.FullName, "resources", "config", file)));
        return document.RootElement.Clone();
    }
}
