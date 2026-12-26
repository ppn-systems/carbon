// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Configuration.Modding.Scripting.Model;
using Carbon.Configuration.Modding.Scripting.Ports;
using Carbon.Primitives.Random;
using Carbon.Testing;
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
    public void Discovery_APackOffByItsManifestButNamedInTheOrder_IsOn()
    {
        this.WriteMod("mod_off", "Off Pack", loadOrder: 10);
        string manifest = Path.Combine(_root, "mod_off", ModPackFormat.ManifestFileName);
        File.WriteAllText(manifest, """{"id":"mod_off","name":"Off Pack","version":"1.0.0","enabled":false}""");
        ModDiscovery.Discover(_root).Should().BeEmpty("nobody chose it");

        ModToggleStore.Save(_root, new ModToggleDocument { LoadOrder = ["mod_off"] });

        ModDiscovery.Discover(_root).Should().ContainSingle().Which.Manifest.Id.Should().Be("mod_off");
        ModDiscovery.DiscoverAll(_root).Should().ContainSingle().Which.IsEnabled.Should().BeTrue();

        ModToggleStore.Save(_root, new ModToggleDocument { LoadOrder = ["mod_off"], DisabledMods = ["mod_off"] });

        ModDiscovery.Discover(_root).Should().BeEmpty("a pack in both lists stays off");
        ModDiscovery.DiscoverAll(_root).Should().ContainSingle().Which.IsEnabled.Should().BeFalse();
    }

    [Theory]
    [InlineData("""{"version":1,"rules":null}""")]
    [InlineData("""{"version":1,"rules":[null]}""")]
    [InlineData("""{"version":1,"rules":[{"event":"on_player_join","actions":null}]}""")]
    [InlineData("""{"version":1,"rules":[{"event":"on_player_join","actions":[null]}]}""")]
    [InlineData("""{"version":1,"rules":[{"event":"on_player_join","actions":[{"type":"reply","text":null}]}]}""")]
    public void LoadFromMods_ScriptWithANull_IsRefusedAndNamesTheScript(string script)
    {
        this.WriteMod("mod_alpha", "Alpha Pack", loadOrder: 10);
        string scripts = Path.Combine(_root, "mod_alpha", "scripts");
        _ = Directory.CreateDirectory(scripts);
        File.WriteAllText(Path.Combine(scripts, "bad.script.json"), script);

        Action load = () => ScriptRuntime.LoadFromMods(ModDiscovery.Discover(_root));

        load.Should().Throw<InvalidDataException>()
            .Which.Should().Match<Exception>(static refused => RefusedConfigFile.NameIn(refused) == "mod_alpha/scripts/bad.script.json");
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
        runtime.Replace(TestScripts.Load("mod_a", firstDoc));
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
        runtime.Replace(TestScripts.Load("mod_b", secondDoc));
        runtime.RuleCount.Should().Be(1);
        runtime.RegisteredCommands.Should().ContainSingle(c => c.Command == "modworld");

        StubScriptContext ctx = new();
        DeterministicRandom rng = new(1);
        ScriptEvent evt = new("overworld", false, false, 7UL, "Hero", 1, string.Empty);
        runtime.ExecuteCommand("modhello", in evt, ctx, ref rng, static _ => true).Should().Be(ScriptCommandStatus.Unknown);
        runtime.ExecuteCommand("modworld", in evt, ctx, ref rng, static _ => true).Should().Be(ScriptCommandStatus.Ran);
        ctx.Replies.Should().Equal("two");
    }

    [Fact]
    public void LoadFromMods_TwoModsUnderOneCommandName_IsRefusedWithBothNames()
    {
        this.WriteScript("mod_alpha", loadOrder: 10, """{"rules":[{"event":"on_command","command":"feast","actions":[]}]}""");
        this.WriteScript("mod_beta", loadOrder: 20, """{"rules":[{"event":"on_command","command":"Feast","actions":[]}]}""");

        Action load = () => ScriptRuntime.LoadFromMods(ModDiscovery.Discover(_root));

        InvalidDataException refused = load.Should().Throw<InvalidDataException>().WithMessage("*mod_alpha*mod_beta*").Which;
        RefusedConfigFile.NameIn(refused).Should().Be("mod_beta/scripts/test.script.json");
        SharedScriptCommand shared = SharedScriptCommand.In(refused)!;
        shared.FirstModId.Should().Be("mod_alpha");
        shared.SecondModId.Should().Be("mod_beta");
        shared.Command.Should().BeEquivalentTo("feast");
    }

    [Fact]
    public void ExecuteCommand_AsksForEachRulesPermissionAndRunsOnlyTheAllowedOnes()
    {
        this.WriteScript("mod_alpha", loadOrder: 10, """
            {"rules":[
              {"event":"on_command","command":"feast","actions":[{"type":"reply","text":"free"}]},
              {"event":"on_command","command":"feast","requiredPermission":"command.gold","actions":[{"type":"reply","text":"paid"}]}
            ]}
            """);
        ScriptRuntime runtime = ScriptRuntime.LoadFromMods(ModDiscovery.Discover(_root));
        StubScriptContext context = new();
        DeterministicRandom rng = new(1);
        ScriptEvent args = new("overworld", false, false, 7UL, "Hero", 1, string.Empty);

        runtime.RegisteredCommands.Should().ContainSingle().Which.RequiredPermissions.Should().Equal(string.Empty, "command.gold");
        runtime.ExecuteCommand("feast", in args, context, ref rng, static required => required.Length == 0).Should().Be(ScriptCommandStatus.Ran);
        context.Replies.Should().Equal("free");
        runtime.ExecuteCommand("feast", in args, context, ref rng, static _ => false).Should().Be(ScriptCommandStatus.Refused);
        context.Replies.Should().Equal("free");
    }

    private void WriteScript(string modId, int loadOrder, string script)
    {
        this.WriteMod(modId, modId, loadOrder);
        string scripts = Path.Combine(_root, modId, "scripts");
        _ = Directory.CreateDirectory(scripts);
        File.WriteAllText(Path.Combine(scripts, "test.script.json"), script);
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
