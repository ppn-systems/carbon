// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The choice of packs: what on, off, up, down and a refresh do to the rows, the warnings and the document to be
/// written. <c>TestData/mod-choice.txt</c> holds the expected report.
/// </summary>
[Collection("GameText")]
public sealed class ModChoiceRecordTests : IDisposable
{
    private static readonly string s_expected = Path.Combine(
        RepositoryPaths.Root, "tests", "desktop", "Carbon.Desktop.Tests", "TestData", "mod-choice.txt");

    private readonly string _mods = Path.Combine(Path.GetTempPath(), $"carbon-choice-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_mods))
        {
            Directory.Delete(_mods, recursive: true);
        }
    }

    [Fact]
    public void Choice_DoesWhatItDid()
    {
        _ = GameText.Initialize("en");
        this.Pack("alpha");
        this.Pack("beta");
        this.Pack("gamma");
        this.Pack("left", "right");
        this.Pack("right", "left");
        this.Pack("needy", "gamma");
        this.Pack("uses_realm", "realm");
        this.Pack("chained", "needy");
        this.Broken("broken");
        File.WriteAllText(Path.Combine(_mods, "mods.json"), """{"loadOrder":["alpha","beta"],"disabledMods":["gamma"]}""");

        ModChoiceStage stage = new(_mods);
        stage.Serve("realm");
        StringBuilder report = new();
        void Step(string name, Action act)
        {
            act();
            _ = report.Append("-- ").Append(name).Append('\n').Append(stage.Describe());
        }

        Step("load", stage.Load);
        Step("on gamma", () => stage.On("gamma"));
        Step("on gamma again", () => stage.On("gamma"));
        Step("off alpha", () => stage.Off("alpha"));
        Step("on alpha", () => stage.On("alpha"));
        Step("up alpha twice", () =>
        {
            stage.Up("alpha");
            stage.Up("alpha");
        });
        Step("up of the first", () => stage.Up("alpha"));
        Step("down beta", () => stage.Down("beta"));
        Step("off gamma", () => stage.Off("gamma"));
        Step("off right", () => stage.Off("right"));
        Step("on an unknown one", () => stage.On("nobody"));
        Step("refresh with one gone and two new", () =>
        {
            Directory.Delete(Path.Combine(_mods, "beta"), recursive: true);
            this.Pack("delta");
            this.PackOff("epsilon");
            stage.Refresh();
        });
        Step("saved and loaded", () =>
        {
            stage.Save();
            stage.Load();
        });
        Step("refresh unchanged", stage.Refresh);
        Step("the server leaves", () =>
        {
            stage.Serve(null);
            stage.Refresh();
        });
        Check("choice", report);
    }

    private void Pack(string id, params string[] needs) => this.Write(id, enabled: true, needs);

    private void PackOff(string id) => this.Write(id, enabled: false);

    private void Write(string id, bool enabled, params string[] needs)
    {
        string root = Path.Combine(_mods, id);
        _ = Directory.CreateDirectory(Path.Combine(root, "assets"));
        string dependencies = string.Join(',', Array.ConvertAll(needs, need => $"\"{need}\""));
        File.WriteAllText(
            Path.Combine(root, "mod.json"),
            $$"""{"id":"{{id}}","name":"Pack {{id}}","version":"1.0.0","enabled":{{(enabled ? "true" : "false")}},"dependencies":[{{dependencies}}]}""");
    }

    private void Broken(string id)
    {
        _ = Directory.CreateDirectory(Path.Combine(_mods, id));
        File.WriteAllText(Path.Combine(_mods, id, "mod.json"), "{");
    }

    private static void Check(string name, StringBuilder actual)
    {
        string header = $"== {name}\n";
        string text = File.Exists(s_expected) ? File.ReadAllText(s_expected).ReplaceLineEndings("\n") : string.Empty;
        string record = header + actual.ToString().ReplaceLineEndings("\n");
        record.Should().Be(text);
    }
}
