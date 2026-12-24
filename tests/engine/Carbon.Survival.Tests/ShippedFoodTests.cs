// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Text.Json;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Survival.Tests;

/// <summary>The food bar counts to 100, so a shipped food that restores less than 5 is a mistake.</summary>
public sealed class ShippedFoodTests
{
    [Fact]
    public void EveryShippedFood_RestoresAtLeastFive()
    {
        using JsonDocument food = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, "food.json")));
        foreach (JsonElement entry in food.RootElement.EnumerateArray())
        {
            entry.GetProperty("nutrition").GetSingle().Should().BeGreaterThanOrEqualTo(5f, entry.GetProperty("itemId").GetString());
        }
    }
}
