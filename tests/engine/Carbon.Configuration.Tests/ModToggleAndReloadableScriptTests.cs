// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Configuration.Modding.Scripting.Model;
using Carbon.Configuration.Modding.Scripting.Ports;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Configuration.Tests;

public sealed class ModToggleAndReloadableScriptTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"carbon-mod-toggle-{Guid.NewGuid():N}");

    [Fact]
    public void ModToggleStore_AndModDiscovery_ShouldHonorLoadOrderAndDisabledMods()
    {
        this.WriteMod("mod_alpha", "Alpha Pack", loadOrder: 10);
        this.WriteMod("mod_beta", "Beta Pack", loadOrder: 20);
        this.WriteMod("mod_gamma", "Gamma Pack", loadOrder: 30);

        ModToggleStore.Save(_root, new ModToggleDocument
        {
            DisabledMods = ["mod_beta"],
            LoadOrder = ["mod_gamma", "mod_alpha"],
        });

        ModToggleDocument loaded = ModToggleStore.Read(_root);
        loaded.DisabledMods.Should().BeEquivalentTo(["mod_beta"]);
        loaded.LoadOrder.Should().Equal("mod_gamma", "mod_alpha");

        IReadOnlyList<ModPack> active = ModDiscovery.Discover(_root);
        active.Should().HaveCount(2);
        active[0].Manifest.Id.Should().Be("mod_gamma");
        active[1].Manifest.Id.Should().Be("mod_alpha");

        DiscoveredModEntry[] all = ModDiscovery.DiscoverAll(_root);
        all.Should().HaveCount(3);
        all[0].Manifest.Id.Should().Be("mod_gamma");
        all[0].IsEnabled.Should().BeTrue();
        all[1].Manifest.Id.Should().Be("mod_alpha");
        all[1].IsEnabled.Should().BeTrue();
        all[2].Manifest.Id.Should().Be("mod_beta");
        all[2].IsEnabled.Should().BeFalse();
    }

    [Fact]
    public void ReloadableScriptRuntime_ShouldSwapRulesAndCommandsAtomically()
    {
        ReloadableScriptRuntime runtime = new();
        runtime.RuleCount.Should().Be(0);
        runtime.RegisteredCommands.Should().BeEmpty();

        ScriptDocument firstDoc = new()
        {
            Rules =
            [
                new ScriptRule
                {
                    Event = "on_command",
                    Command = "modhello",
                    Description = "First",
                    Actions = [new ScriptAction { Type = "reply", Text = "one" }],
                },
            ],
        };
        runtime.Replace(ScriptRuntime.LoadFromDocuments([("mod_a", firstDoc, "a.script.json")]));
        runtime.RuleCount.Should().Be(1);
        runtime.RegisteredCommands.Should().ContainSingle(c => c.Command == "modhello");

        ScriptDocument secondDoc = new()
        {
            Rules =
            [
                new ScriptRule
                {
                    Event = "on_command",
                    Command = "modworld",
                    Description = "Second",
                    Actions = [new ScriptAction { Type = "reply", Text = "two" }],
                },
            ],
        };
        runtime.Replace(ScriptRuntime.LoadFromDocuments([("mod_b", secondDoc, "b.script.json")]));
        runtime.RuleCount.Should().Be(1);
        runtime.RegisteredCommands.Should().ContainSingle(c => c.Command == "modworld");

        StubScriptContext ctx = new();
        DeterministicRandom rng = new(1);
        ScriptEvent evt = new("overworld", false, false, 7UL, "Hero", 1, string.Empty);
        runtime.TryExecuteCommand("modhello", in evt, ctx, ref rng, out int oldSteps).Should().BeFalse();
        oldSteps.Should().Be(0);
        runtime.TryExecuteCommand("modworld", in evt, ctx, ref rng, out int newSteps).Should().BeTrue();
        newSteps.Should().BeGreaterThan(0);
        ctx.Replies.Should().Equal("two");
    }

    private void WriteMod(string id, string name, int loadOrder)
    {
        string dir = Path.Combine(_root, id);
        _ = Directory.CreateDirectory(Path.Combine(dir, "assets", "localization"));
        File.WriteAllText(
            Path.Combine(dir, "mod.json"),
            $$"""
            {
              "id": "{{id}}",
              "name": "{{name}}",
              "version": "1.0.0",
              "loadOrder": {{loadOrder}}
            }
            """);
        File.WriteAllText(Path.Combine(dir, "assets", "localization", "en.ini"), $"[test]\n{id}=1\n");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private sealed class StubScriptContext : IScriptContext
    {
        public List<string> Replies { get; } = [];

        public void Announce(string worldId, string message) { }
        public void Reply(ulong playerConnectionId, string message) => this.Replies.Add(message);
        public void GrantItem(ulong playerConnectionId, string itemCode, int count) { }
        public void GrantGold(ulong playerConnectionId, int amount) { }
        public void GrantXp(ulong playerConnectionId, int amount) { }
        public void ApplyEffect(ulong playerConnectionId, string effectKey, float durationSeconds, int level) { }
        public void SummonMonster(string worldId, ulong nearConnectionId, string monsterId, int count) { }
        public void SetWeather(string worldId, string weather) { }
        public void SetNightEvent(string worldId, string eventName) { }
    }
}
