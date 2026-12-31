// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Items.Definitions;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 217: a boat is art, listed in its own catalogue, and refused with a reason when it is not whole.</summary>
public sealed class BoatArtTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("carbon-boat-mod").FullName;

    private static string ArtRoot => Path.Combine(RepositoryPaths.Root, "resources", "art");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void EveryItemWithABoatSpeed_HasABoat()
    {
        ItemCatalog items = ItemCatalog.LoadFromJson(File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, "items.json")));
        uint[] sailed = [.. Enumerable.Range(1, 1000).Select(i => (uint)i)
            .Where(id => items.TryGet(id, out ItemCatalogEntry? item) && item!.BoatSpeed > 0f)];

        sailed.Should().NotBeEmpty();
        sailed.Where(id => !MountStage.Art.TryGetRide(id, out CompiledRideArt? boat) || boat.Drive == RideDrive.Legs).Should().BeEmpty();
    }

    [Theory]
    [InlineData("wood_boat", "row_side")]
    [InlineData("wood_boat", "row_front")]
    [InlineData("wood_boat", "row_back")]
    [InlineData("sail_boat", "fill")]
    public void ARigWithoutAClipItNeeds_IsRefusedWithItsName(string boat, string clip)
    {
        // Renamed, not removed: a rig must still define some clip.
        this.WriteMod(
            boat,
            rig =>
            {
                JsonObject clips = rig["animations"]!.AsObject();
                JsonNode found = clips[clip]!.DeepClone();
                clips.Remove(clip);
                clips["other"] = found;
            },
            entry => { });

        Action load = () => VectorArtLibrary.LoadFromDirectory(ArtRoot, [_root]);

        load.Should().Throw<Exception>().Which.Message.Should().Contain($"'{clip}'").And.Contain(boat);
    }

    [Theory]
    [InlineData("blades")]
    [InlineData("length")]
    [InlineData("seat")]
    public void AnEntryWithoutWhatABoatNeeds_IsRefused(string missing)
    {
        this.WriteMod("wood_boat", rig => { }, entry => entry.Remove(missing));

        Action load = () => VectorArtLibrary.LoadFromDirectory(ArtRoot, [_root]);

        load.Should().Throw<Exception>().Which.Message.Should().Contain("wood_boat");
    }

    // A mod folder that replaces one shipped boat with a changed copy of itself.
    private void WriteMod(string boat, Action<JsonNode> changeRig, Action<JsonObject> changeEntry)
    {
        string source = Path.Combine(ArtRoot, "boats");
        string folder = Directory.CreateDirectory(Path.Combine(_root, "boats")).FullName;
        JsonNode rig = JsonNode.Parse(File.ReadAllText(Path.Combine(source, boat + ".cvg.json")))!;
        changeRig(rig);
        File.WriteAllText(Path.Combine(folder, boat + ".cvg.json"), rig.ToJsonString());
        File.Copy(Path.Combine(source, boat + "_front.cvg.json"), Path.Combine(folder, boat + "_front.cvg.json"));

        JsonNode catalog = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "catalog.cvg.json")))!;
        JsonArray entries = catalog["boats"]!.AsArray();
        JsonObject entry = entries.Single(e => e!["id"]!.GetValue<string>() == boat)!.DeepClone().AsObject();
        changeEntry(entry);
        entries.Clear();
        entries.Add(entry);
        File.WriteAllText(Path.Combine(folder, "catalog.cvg.json"), catalog.ToJsonString());
    }
}
