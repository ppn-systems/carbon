// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Economy;
using Carbon.Items.Definitions;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Farming;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Holding the interact key repeats the farm action it started.</summary>
public sealed class FarmRepeatTests
{
    private const double AfterHold = 1.0 + FarmRepeat.HoldSeconds;

    private static readonly FarmingRules s_rules = FarmingRules.LoadFromJson(
        File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, "farming.json")));

    private static readonly StructureCatalog s_structures = StructureCatalog.LoadEmbedded();

    [Fact]
    public void Held_PlantsTheNextPlot_OneAnswerAtATime()
    {
        (RecordingWorldSession session, InteractionController interaction) = NewFarm(CropKind.None, CropKind.None);
        interaction.TryInteract(new RecordingWindows(opens: false)).Should().BeTrue();
        interaction.UpdateHold(held: true, now: 1.0);

        interaction.UpdateHold(held: true, now: AfterHold);
        session.Commands.Should().HaveCount(1, "the first request is still unanswered");

        session.Farming.Plots!.NoteAnswer(accepted: true);
        interaction.UpdateHold(held: true, now: AfterHold);

        session.Commands.Should().HaveCount(2).And.OnlyHaveUniqueItems().And.AllSatisfy(c => c.Should().StartWith("Farm(Plant,"));
    }

    [Fact]
    public void Tapped_ActsOnce()
    {
        (RecordingWorldSession session, InteractionController interaction) = NewFarm(CropKind.None, CropKind.None);
        interaction.TryInteract(new RecordingWindows(opens: false)).Should().BeTrue();
        session.Farming.Plots!.NoteAnswer(accepted: true);
        interaction.UpdateHold(held: true, now: 1.0);

        interaction.UpdateHold(held: false, now: 1.1);
        interaction.UpdateHold(held: true, now: AfterHold);

        session.Commands.Should().HaveCount(1);
    }

    [Fact]
    public void Held_StopsAtARefusal()
    {
        (RecordingWorldSession session, InteractionController interaction) = NewFarm(CropKind.None, CropKind.None);
        interaction.TryInteract(new RecordingWindows(opens: false)).Should().BeTrue();
        interaction.UpdateHold(held: true, now: 1.0);
        session.Farming.Plots!.NoteAnswer(accepted: false);

        interaction.UpdateHold(held: true, now: AfterHold);

        session.Commands.Should().HaveCount(1);
    }

    [Fact]
    public void Held_NeverClears()
    {
        (RecordingWorldSession session, InteractionController interaction) = NewFarm(CropKind.Wheat, CropKind.Wheat);
        session[0] = Held("hoe", session);
        _ = interaction.Refresh();
        interaction.TryInteract(new RecordingWindows(opens: false)).Should().BeTrue();
        interaction.UpdateHold(held: true, now: 1.0);
        session.Farming.Plots!.NoteAnswer(accepted: true);

        interaction.UpdateHold(held: true, now: AfterHold);

        session.Commands.Should().ContainSingle().Which.Should().StartWith("Farm(Clear,");
    }

    private static (RecordingWorldSession Session, InteractionController Interaction) NewFarm(params CropKind[] crops)
    {
        FarmPlotStore store = new() { Rules = s_rules };
        RecordingWorldSession session = new()
        {
            World = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)),
            FarmPlots = store,
        };
        float tile = session.ChunkWorld.TileSize;
        session.PlayerPosition = new Vector2(10.5f * tile, 4.5f * tile);
        session[0] = Held("wheat_seed", session);

        s_structures.TryGet(StructureKind.FarmPlot, out StructureDefinition definition).Should().BeTrue();
        using FarmPlotsChangedEvent packet = new();
        packet.TileXs = new int[crops.Length];
        packet.TileYs = new int[crops.Length];
        packet.Crops = new byte[crops.Length];
        packet.PlotFlags = new byte[crops.Length];
        packet.GrownSeconds = new int[crops.Length];
        packet.WateredSeconds = new int[crops.Length];
        for (int i = 0; i < crops.Length; i++)
        {
            StructureTile structure = definition.CreateTile();
            session.ChunkWorld.Buildings.PlaceStructure(10 + i, 5, in structure);
            packet.TileXs[i] = 10 + i;
            packet.TileYs[i] = 5;
            packet.Crops[i] = (byte)crops[i];
        }

        store.Apply(packet, 0);
        InteractionController interaction = new(session);
        _ = interaction.Refresh();
        return (session, interaction);
    }

    private static ItemSlot Held(string code, RecordingWorldSession session)
    {
        session.Items.Rules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? entry).Should().BeTrue();
        return new ItemSlot(entry!.Id, 10);
    }
}
