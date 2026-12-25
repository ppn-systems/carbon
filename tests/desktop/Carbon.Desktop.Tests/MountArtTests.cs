// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Carbon.Desktop.VectorArt;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 188: a mount is art, listed in its own catalogue, and a mod adds one by writing files.</summary>
public sealed class MountArtTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("carbon-mount-mod").FullName;

    private static string ArtRoot => Path.Combine(RepositoryPaths.Root, "resources", "art");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void TryGetMount_FindsTheThreeAnimals()
    {
        foreach (uint item in (uint[])[440U, 441U, 442U])
        {
            MountStage.Art.TryGetMount(item, out CompiledMountArt? mount).Should().BeTrue($"item {item}");
            mount!.ItemId.Should().Be(item);
        }
    }

    [Fact]
    public void EveryItemWithAMountSpeed_HasAMount()
    {
        ItemCatalog items = ItemCatalog.LoadFromJson(File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, "items.json")));
        uint[] ridden = [.. Enumerable.Range(1, 1000).Select(i => (uint)i)
            .Where(id => items.TryGet(id, out ItemCatalogEntry? item) && item!.MountSpeed > 0f)];

        ridden.Should().NotBeEmpty();
        ridden.Where(id => !MountStage.Art.TryGetMount(id, out _)).Should().BeEmpty();
    }

    [Fact]
    public void ModWithOnlyAMountCatalogue_AddsAMountAndReplacesOne()
    {
        this.WriteMod(entries =>
        {
            entries.Add(this.Copy(entries, "grey_wolf", "mod_beast", 999U));
            entries.Add(this.Copy(entries, "forest_stag", "mod_horse", 440U));
            entries.RemoveAt(0);
            entries.RemoveAt(0);
            entries.RemoveAt(0);
        });

        VectorArtLibrary art = VectorArtLibrary.LoadFromDirectory(ArtRoot, [_root]);

        art.TryGetMount(999U, out CompiledMountArt? added).Should().BeTrue();
        added!.Id.Should().Be("mod_beast");
        art.TryGetMount(440U, out CompiledMountArt? replaced).Should().BeTrue();
        replaced!.Id.Should().Be("mod_horse");
        art.TryGetMount(441U, out _).Should().BeTrue("the animals a mod does not name stay");
    }

    [Theory]
    [InlineData("seat")]
    [InlineData("missingFile")]
    [InlineData("ownClips")]
    public void BrokenEntry_IsRefused(string fault)
    {
        this.WriteMod(entries =>
        {
            JsonObject entry = this.Copy(entries, "grey_wolf", "mod_beast", 999U);
            switch (fault)
            {
                case "seat":
                    entry.Remove("seat");
                    break;
                case "missingFile":
                    entry["file"] = "mounts/absent.cvg.json";
                    break;
                default:
                    entry["frontFile"] = entry["file"]!.GetValue<string>();
                    break;
            }

            entries.Clear();
            entries.Add(entry);
        });

        Action load = () => VectorArtLibrary.LoadFromDirectory(ArtRoot, [_root]);

        load.Should().Throw<Exception>().Which.Message.Should().ContainAny("mod_beast", "absent.cvg.json");
    }

    // A mod folder holding a copy of the shipped catalogue as the test rewrites it.
    private void WriteMod(Action<JsonArray> change)
    {
        string source = Path.Combine(ArtRoot, "mounts", "catalog.cvg.json");
        JsonNode catalog = JsonNode.Parse(File.ReadAllText(source))!;
        string folder = Directory.CreateDirectory(Path.Combine(_root, "mounts")).FullName;
        change(catalog["mounts"]!.AsArray());
        File.WriteAllText(Path.Combine(folder, "catalog.cvg.json"), catalog.ToJsonString());
    }

    // The files of a shipped animal under a new name, and the entry that names them.
    private JsonObject Copy(JsonArray entries, string from, string to, uint item)
    {
        string source = Path.Combine(ArtRoot, "mounts");
        string folder = Directory.CreateDirectory(Path.Combine(_root, "mounts")).FullName;
        File.Copy(Path.Combine(source, from + ".cvg.json"), Path.Combine(folder, to + ".cvg.json"), overwrite: true);
        File.WriteAllText(
            Path.Combine(folder, to + "_front.cvg.json"),
            File.ReadAllText(Path.Combine(source, from + "_front.cvg.json")).Replace(from + ".cvg.json", to + ".cvg.json", StringComparison.Ordinal));

        JsonObject entry = entries.Single(e => e!["id"]!.GetValue<string>() == from)!.DeepClone().AsObject();
        entry["itemId"] = item;
        entry["id"] = to;
        entry["file"] = $"mounts/{to}.cvg.json";
        entry["frontFile"] = $"mounts/{to}_front.cvg.json";
        return entry;
    }
}
