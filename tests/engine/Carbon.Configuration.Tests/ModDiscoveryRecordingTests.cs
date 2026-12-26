// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using Carbon.Configuration.Modding;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Configuration.Tests;

/// <summary>What a client leaves out of a <c>mods/</c> folder, and what a server says to the same folder.</summary>
public sealed partial class ModDiscoveryRecordingTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("carbon-mods-recording-");
    private readonly List<string> _actual = [];

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public void Discover_EachFaultOfAFolder_AnswersAsRecorded()
    {
        this.Case("two good packs", mods => { Pack(mods, "beta"); Pack(mods, "alpha"); });
        this.Case("no mods folder", Directory.Delete);
        this.Case("malformed manifest", mods => { Manifest(mods, "bad", "{"); Pack(mods, "good"); });
        this.Case("manifest without a name", mods => Manifest(mods, "bad", """{ "id": "bad" }"""));
        this.Case("two malformed manifests", mods => { Manifest(mods, "worse", "{"); Manifest(mods, "bad", """{ "id": "BAD" }"""); });
        this.Case("folder without a manifest", mods => Directory.CreateDirectory(Path.Combine(mods, "empty")));
        this.Case("archive that is no zip", mods => File.WriteAllText(Path.Combine(mods, "bad.zip"), "no zip"));
        this.Case("archive without a manifest", mods => Archive(mods, "bare.zip", "readme.txt", "hi"));
        this.Case("archive with a file of a type not allowed", mods => Archive(mods, "dll.cpack", "run.dll", "x"));
        this.Case("good archive", mods => Archive(mods, "good.zip", "mod.json", Json("zipped")));
        this.Case("one id twice", mods => { Manifest(mods, "first", Json("twin")); Manifest(mods, "second", Json("twin")); Pack(mods, "good"); });
        this.Case("one id in a folder and an archive", mods => { Pack(mods, "twin"); Archive(mods, "twin.zip", "mod.json", Json("twin")); });
        this.Case("missing dependency", mods => { Pack(mods, "needy", "absent"); Pack(mods, "behind", "needy"); });
        this.Case("disabled dependency", mods => { Pack(mods, "needy", "base"); Pack(mods, "base"); Toggle(mods, """{ "disabledMods": ["base"] }"""); });
        this.Case("dependency cycle", mods => { Pack(mods, "one", "two"); Pack(mods, "two", "one"); Pack(mods, "behind", "one"); Pack(mods, "good"); });
        this.Case("broken dependency", mods => { Manifest(mods, "base", "{"); Pack(mods, "needy", "base"); });
        this.Case("unreadable mods.json", mods => { Pack(mods, "good"); Toggle(mods, "{"); });
        this.Case("unreadable mods.json and a malformed manifest", mods => { Manifest(mods, "bad", "{"); Toggle(mods, "{"); });
        this.Case("switched off by its manifest", mods => Manifest(mods, "quiet", Json("quiet", enabled: false)));
        this.Case("named by the load order", mods =>
        {
            Manifest(mods, "quiet", Json("quiet", enabled: false));
            Pack(mods, "loud");
            Toggle(mods, """{ "loadOrder": ["quiet", "loud"] }""");
        });
        this.Case("malformed script", mods =>
        {
            Pack(mods, "scripted");
            string scripts = Directory.CreateDirectory(Path.Combine(mods, "scripted", "scripts")).FullName;
            File.WriteAllText(Path.Combine(scripts, "a.script.json"), "{");
        });
        this.Case("refused by the client's check", mods => { Pack(mods, "unwanted"); Pack(mods, "needy", "unwanted"); Pack(mods, "good"); });

        string recording = Path.Combine(RepositoryPaths.Root, "tests", "engine", "Carbon.Configuration.Tests", "Recordings", "mods.txt");
        _actual.Should().Equal(File.ReadAllLines(recording));
    }

    [GeneratedRegex("_[0-9a-f]{16}")]
    private static partial Regex ExtractedFolderHash();

    private static string Json(string id, bool enabled = true, params string[] dependencies) =>
        $$"""{ "id": "{{id}}", "name": "{{id}}", "enabled": {{(enabled ? "true" : "false")}}, "dependencies": [{{string.Join(", ", dependencies.Select(d => $"\"{d}\""))}}] }""";

    private static void Manifest(string mods, string folder, string json)
    {
        string directory = Directory.CreateDirectory(Path.Combine(mods, folder)).FullName;
        File.WriteAllText(Path.Combine(directory, ModPackFormat.ManifestFileName), json);
    }

    private static void Pack(string mods, string id, params string[] dependencies) => Manifest(mods, id, Json(id, true, dependencies));

    private static void Toggle(string mods, string json) => File.WriteAllText(Path.Combine(mods, ModPackFormat.ToggleFileName), json);

    private static void Archive(string mods, string file, string entry, string text)
    {
        using ZipArchive zip = ZipFile.Open(Path.Combine(mods, file), ZipArchiveMode.Create);
        using StreamWriter writer = new(zip.CreateEntry(entry).Open());
        writer.Write(text);
    }

    private static void Refuse(ModPack pack)
    {
        if (pack.Manifest.Id == "unwanted")
        {
            throw new InvalidDataException("The client cannot read it.");
        }
    }

    private void Case(string name, Action<string> arrange)
    {
        string mods = Directory.CreateDirectory(Path.Combine(_root.FullName, _actual.Count.ToString(System.Globalization.CultureInfo.InvariantCulture))).FullName;
        arrange(mods);

        this.Line(name, "server", mods, () => string.Join(", ", ModDiscovery.Discover(mods).Select(pack => pack.Manifest.Id)));
        this.Line(name, "client", mods, () =>
        {
            List<ModLeftOut> leftOut = [];
            IReadOnlyList<ModPack> loaded = ModDiscovery.DiscoverAvailable(mods, leftOut, check: Refuse);
            return $"{string.Join(", ", loaded.Select(pack => pack.Manifest.Id))}; left out {Faults(leftOut)}";
        });
        this.Line(name, "list", mods, () =>
        {
            List<ModLeftOut> leftOut = [];
            DiscoveredModEntry[] entries = ModDiscovery.DiscoverAll(mods, leftOut: leftOut, check: Refuse);
            return $"{string.Join(", ", entries.Select(entry => entry.Manifest.Id + (entry.IsEnabled ? " on" : " off")))}; left out {Faults(leftOut)}";
        });
    }

    private static string Faults(List<ModLeftOut> leftOut) =>
        string.Join(", ", leftOut.Select(fault => $"[{fault.Pack} {fault.Reason} {fault.Detail}]"));

    private void Line(string name, string caller, string mods, Func<string> run)
    {
        string outcome;
        try
        {
            outcome = run();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            outcome = $"{ex.GetType().Name}: {ex.Message}";
        }

        outcome = ExtractedFolderHash().Replace(outcome.Replace(mods, "<mods>", StringComparison.Ordinal), "_<hash>");
        _actual.Add($"{name}, {caller} => {outcome.ReplaceLineEndings("\\n")}");
    }
}
