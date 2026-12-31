// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;
using Carbon.Desktop.Hud.Minimap.WorldMap.Painters;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Explored World Map archive, custom pin workflow, navigation arrows, persistence, and icon upgrades.</summary>
public sealed class WorldMapTests
{
    private const float TileSize = 32f;

    [Fact]
    public void Archive_RetainsExploredChunks_AndReloadsFromDisk()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "carbon-worldmap-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            ChunkWorld2D world = new(new ProceduralWorldGenerator(9001UL), TileSize);
            Vector2 origin = new(16f * TileSize, 16f * TileSize);
            world.UpdateAroundPosition(origin, chunkRadius: 2, evictionRadius: 4);

            ExploredMap archive = new(tempDir);
            archive.BindWorld(9001UL, "Aria");
            archive.TakeLoadedMap(wait: true);
            archive.RecordAroundPlayer(world, null, origin, 0f, exploreRadiusChunks: 1);

            archive.Chunks.Count.Should().BeGreaterThanOrEqualTo(9, "3x3 chunks around player were explored");
            archive.Chunks.TryGetBiome(16, 16, out _).Should().BeTrue("explored center tile retains biome history");

            // Walking far away evicts old chunks from ChunkWorld2D, but archive keeps them.
            Vector2 far = new(2000f * TileSize, 2000f * TileSize);
            world.UpdateAroundPosition(far, chunkRadius: 1, evictionRadius: 2);
            world.Chunks.TryGet(0, 0, out _).Should().BeFalse("chunk (0,0) was evicted from live streaming");
            archive.Chunks.IsExplored(0, 0).Should().BeTrue("chunk (0,0) remains in explored history");

            MapPinEntry? pin = archive.Pins.Add(42.5f, -18.25f, MapPinIconKind.Home, "Base Camp", activateNavigation: true);
            pin.Should().NotBeNull();
            archive.TrySave(force: true);

            // Reload from disk in a fresh archive instance.
            ExploredMap reloaded = new(tempDir);
            reloaded.BindWorld(9001UL, "Aria");
            reloaded.TakeLoadedMap(wait: true);
            reloaded.Chunks.IsExplored(0, 0).Should().BeTrue("explored chunks persist across sessions");
            reloaded.Pins.All.Should().ContainSingle(p => p.Name == "Base Camp" && p.Icon == MapPinIconKind.Home);
            reloaded.Way.TryGetTarget(out MapNavigationTarget target).Should().BeTrue();
            target.TileX.Should().BeApproximately(42.5f, 0.01f);
            target.TileY.Should().BeApproximately(-18.25f, 0.01f);

            // A map explored under another generator version is never drawn over the current world.
            string saved = Directory.GetFiles(tempDir, "*.cmap").Should().ContainSingle().Subject;
            File.Move(saved, saved.Replace($"_g{ProceduralWorldGenerator.GeneratorVersion}_", $"_g{ProceduralWorldGenerator.GeneratorVersion - 1}_", StringComparison.Ordinal));
            ExploredMap afterUpgrade = new(tempDir);
            afterUpgrade.BindWorld(9001UL, "Aria");
            afterUpgrade.TakeLoadedMap(wait: true);
            afterUpgrade.Chunks.Count.Should().Be(0, "the old generator's terrain is not this world's");
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Archive_PinWorkflow_ArmNameTrackArriveAndDelete()
    {
        ExploredMap archive = new(string.Empty);
        archive.BindWorld(77UL, "Hero");

        WorldMapUiState mapUi = new() { ArmedPinIcon = MapPinIconKind.Treasure };

        // Placing pin with chosen icon and editing its name
        MapPinEntry? pin = archive.Pins.Add(100f, 50f, mapUi.ArmedPinIcon.Value, null, activateNavigation: true);
        pin.Should().NotBeNull();
        mapUi.SelectPin(pin, focusNameEditor: true, startBlankDraft: true);
        mapUi.PinName.Text.Should().BeEmpty();

        // Reverting when left blank keeps the previous/default name safely
        WorldMapInputController.CommitOrRevertDraftName(mapUi, archive.Pins);
        archive.Pins.Find(pin!.Id)!.Name.Should().Be(mapUi.PreEditPinName);

        foreach (char c in "Gold Mine")
        {
            mapUi.PinName.AppendChar(c).Should().BeTrue();
        }

        mapUi.PinName.Text.Should().Be("Gold Mine");
        WorldMapInputController.CommitOrRevertDraftName(mapUi, archive.Pins);
        archive.Pins.Find(pin.Id)!.Name.Should().Be("Gold Mine");
        archive.Pins.Find(pin.Id)!.Icon.Should().Be(MapPinIconKind.Treasure);

        // Far away: not arrived yet
        archive.Way.CheckArrival(new Vector2(0f, 0f), TileSize, 5f, out _).Should().BeFalse();
        archive.Way.TryGetTarget(out _).Should().BeTrue();

        // Walk within arrival radius: navigation clears automatically with label
        archive.Way.CheckArrival(new Vector2(98f * TileSize, 51f * TileSize), TileSize, 5f, out string arrived).Should().BeTrue();
        arrived.Should().Be("Gold Mine");
        archive.Way.TryGetTarget(out _).Should().BeFalse();

        // Pin remains saved until explicitly deleted
        archive.Pins.All.Should().HaveCount(1);
        archive.Pins.Remove(pin.Id).Should().BeTrue();
        archive.Pins.All.Should().BeEmpty();
    }

    [Fact]
    public void Archive_DeathMarker_TracksAndClears()
    {
        ExploredMap archive = new(string.Empty);
        archive.BindWorld(55UL, "Tester");

        archive.Way.RecordDeath(new Vector2(20f * TileSize, -12f * TileSize), TileSize);
        archive.Way.LastDeathTile.Should().NotBeNull();

        archive.Way.TrackDeath(true);
        archive.Way.TryGetTarget(out MapNavigationTarget target).Should().BeTrue();
        target.IsDeathMarker.Should().BeTrue();
        target.TileX.Should().BeApproximately(20f, 0.01f);

        archive.Way.ClearDeath();
        archive.Way.LastDeathTile.Should().BeNull();
        archive.Way.TryGetTarget(out _).Should().BeFalse();
    }

    [Theory]
    [InlineData(700, 500)]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void Layout_LegendCard_FitsInsideTheMapAboveTheStatusStrip(int width, int height)
    {
        WorldMapLayout layout = WorldMapLayout.Compute(width, height);

        layout.LegendCard.X.Should().BeGreaterThanOrEqualTo(layout.MapViewport.X);
        layout.LegendCard.Right.Should().BeLessThanOrEqualTo(layout.MapViewport.Right);
        layout.LegendCard.Y.Should().BeGreaterThan(layout.LegendButton.Bottom);
        layout.LegendCard.Bottom.Should().BeLessThan(layout.MapStatusStrip.Y, "the legend must not cover the cursor readout");
        layout.GetLegendGlyphCenter(WorldMapLayout.LegendRowCount - 1).Y.Should().BeLessThan(layout.LegendCard.Bottom);
    }

    [Theory]
    [InlineData(0.08f)]
    [InlineData(0.5f)]
    [InlineData(2f)]
    [InlineData(9f)]
    public void ScaleBarTiles_DrawsAPowerOfTwoBetween60And140Pixels(float pixelsPerTile)
    {
        int tiles = WorldMapStatusPainter.ScaleBarTiles(pixelsPerTile);

        (tiles & (tiles - 1)).Should().Be(0, "scale lengths are powers of two");
        (tiles * pixelsPerTile).Should().BeInRange(60f, 140f);
    }

    [Fact]
    public void ClampToRim_PutsAFarPointOnTheCircleInItsDirectionAndKeepsNearOnes()
    {
        MinimapView view = new(0f, 0f, 32f, new RectangleF(100f, 100f, 200f, 200f));
        Vector2 centre = new(200f, 200f);

        Vector2 far = MinimapIconCollector.ClampToRim(in view, new Vector2(900f, 200f));
        far.Y.Should().BeApproximately(200f, 0.01f);
        (far - centre).Length().Should().BeApproximately(100f - MinimapIconCollector.RimHintInset, 0.01f);
        MinimapIconCollector.ClampToRim(in view, new Vector2(210f, 190f)).Should().Be(new Vector2(210f, 190f));
    }

    [Fact]
    public void LandmarkNameKey_GivesEachSettlementStyleItsOwnName()
    {
        PointOfInterestKind[] kinds =
        [
            PointOfInterestKind.RiverVillage, PointOfInterestKind.DesertVillage, PointOfInterestKind.SnowVillage,
            PointOfInterestKind.SwampVillage, PointOfInterestKind.MountainShrine,
        ];

        kinds.Select(WorldMapLandmarkNames.Key).Should().OnlyHaveUniqueItems();

        MapLandmarkKind[] landmarkKinds =
        [
            MapLandmarkKind.RiverVillage, MapLandmarkKind.DesertVillage, MapLandmarkKind.SnowVillage,
            MapLandmarkKind.SwampVillage, MapLandmarkKind.MountainShrine, MapLandmarkKind.CaveEntrance, MapLandmarkKind.CaveExit,
        ];

        landmarkKinds.Select(WorldMapLandmarkNames.Key).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void WorldMapView_ProjectAndScreenToTile_RoundTripAccurately()
    {
        RectangleF viewport = new(100f, 80f, 600f, 400f);
        WorldMapView view = new(120f, -30f, 80f, viewport);

        Vector2 screen = view.Project(145.5f, -12.25f);
        (float tx, float ty) = view.ScreenToTile(screen);

        tx.Should().BeApproximately(145.5f, 1e-3f);
        ty.Should().BeApproximately(-12.25f, 1e-3f);
    }

    [Fact]
    public void MinimapCollector_DistinguishesBossEliteAndShrines()
    {
        Vector2 origin = new(10.5f * TileSize, 10.5f * TileSize);
        MinimapView view = MinimapView.Create(origin, TileSize, 1, new RectangleF(0f, 0f, 180f, 180f));
        INpcCapabilityLookup npcs = new EmptyNpcLookup();
        RemoteEntityView[] remotes =
        [
            new RemoteEntityView(1, EntityKind.Monster, "Goblin", origin + new Vector2(TileSize, 0f), Vector2.Zero, 10f, 10f, 10f, Rank: MonsterRank.Normal),
            new RemoteEntityView(2, EntityKind.Monster, "Alpha", origin + new Vector2(2f * TileSize, 0f), Vector2.Zero, 10f, 10f, 10f, Rank: MonsterRank.Elite),
            new RemoteEntityView(3, EntityKind.Monster, "Dragon", origin + new Vector2(3f * TileSize, 0f), Vector2.Zero, 10f, 10f, 10f, Rank: MonsterRank.Boss),
        ];

        Span<MinimapIcon> icons = stackalloc MinimapIcon[8];
        int count = MinimapIconCollector.Collect(null, remotes, npcs, 0, in view, TileSize, icons);

        count.Should().Be(3);
        icons[0].Kind.Should().Be(MinimapIconKind.Monster);
        icons[1].Kind.Should().Be(MinimapIconKind.MonsterElite);
        icons[2].Kind.Should().Be(MinimapIconKind.MonsterBoss);

        MinimapIconCollector.Classify(
            new RemoteEntityView(4, EntityKind.Monster, "Lord", origin, Vector2.Zero, 10f, 10f, 10f, Rank: MonsterRank.Champion),
            npcs).Should().Be(MinimapIconKind.MonsterElite);
        MinimapIconCollector.Classify(
            new RemoteEntityView(5, EntityKind.Monster, "Leviathan", origin, Vector2.Zero, 10f, 10f, 10f, Rank: MonsterRank.Mythic),
            npcs).Should().Be(MinimapIconKind.MonsterBoss);
    }

    [Fact]
    public void HudUiState_WorldMapModal_TracksActiveModalAndTextCapture()
    {
        HudUiState state = new();
        using HudOverlayRenderer hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), state);
        state.Windows.HasOpen.Should().BeFalse();

        state.Windows.Open(hud.WorldMapWindow);
        hud.WorldMapWindow.Map.IsEditingPinName = true;
        state.Windows.HasOpen.Should().BeTrue();
        hud.WorldMapWindow.IsCapturingText.Should().BeTrue();

        state.Windows.CloseAll();
        hud.WorldMapWindow.IsOpen.Should().BeFalse();
        hud.WorldMapWindow.IsCapturingText.Should().BeFalse();
        state.Windows.HasOpen.Should().BeFalse();
    }

    [Fact]
    public void FormatDistance_FormatsCleanlyWithoutAllocation()
    {
        Span<char> buf = stackalloc char[16];
        ReadOnlySpan<char> text = MinimapNavigationBanner.FormatDistance(142, "tiles", buf);
        text.ToString().Should().Be("142 tiles");
    }

    [Fact]
    public void Archive_DiscoversAndPersistsCaveEntranceAndCaveExitLandmarks()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "carbon-cavemap-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            ProceduralWorldGenerator overworldGen = new(1337UL);
            CaveEntranceSite site = default;
            for (int cy = -5; cy <= 5 && !site.Exists; cy++)
            {
                for (int cx = -5; cx <= 5 && !site.Exists; cx++)
                {
                    site = overworldGen.Caves.GetCell(cx, cy);
                }
            }

            site.Exists.Should().BeTrue();
            Vector2 sitePos = new((site.TileX + 0.5f) * TileSize, (site.TileY + 0.5f) * TileSize);

            ChunkWorld2D overworld = new(overworldGen, TileSize);
            overworld.UpdateAroundPosition(sitePos, chunkRadius: 2, evictionRadius: 4);
            ExploredMap overworldArchive = new(tempDir);
            overworldArchive.BindWorld(1337UL, "Aria", "overworld");
            overworldArchive.TakeLoadedMap(wait: true);
            overworldArchive.RecordAroundPlayer(overworld, null, sitePos, 0f, exploreRadiusChunks: 1);
            overworldArchive.Chunks.Landmarks.Should().ContainSingle(p => p.Type == MapLandmarkKind.CaveEntrance && p.TileX == site.TileX && p.TileY == site.TileY);
            overworldArchive.TrySave(force: true);

            ExploredMap overworldReloaded = new(tempDir);
            overworldReloaded.BindWorld(1337UL, "Aria", "overworld");
            overworldReloaded.TakeLoadedMap(wait: true);
            overworldReloaded.Chunks.Landmarks.Should().ContainSingle(p => p.Type == MapLandmarkKind.CaveEntrance && p.TileX == site.TileX && p.TileY == site.TileY);

            ChunkWorld2D caverns = new(new CavernWorldGenerator(1337UL), TileSize);
            caverns.UpdateAroundPosition(sitePos, chunkRadius: 2, evictionRadius: 4);
            ExploredMap cavernArchive = new(tempDir);
            cavernArchive.BindWorld(1337UL, "Aria", "caverns");
            cavernArchive.TakeLoadedMap(wait: true);
            cavernArchive.RecordAroundPlayer(caverns, null, sitePos, 0f, exploreRadiusChunks: 1);
            cavernArchive.Chunks.Landmarks.Should().ContainSingle(p => p.Type == MapLandmarkKind.CaveExit && p.TileX == site.TileX && p.TileY == site.TileY);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private sealed class EmptyNpcLookup : INpcCapabilityLookup
    {
        public NpcCapabilities GetNpcCapabilities(ushort archetypeId) => NpcCapabilities.None;
    }
}
