// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Hud.Activities.Quests.Presentation;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Chat.Messages;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Elements.Trackers;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Minimap.Travel;
using Carbon.Maps.Biomes;
using Carbon.Maps.Landmarks;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The places that speak of a village once the hero has seen it (ADR-152 D6).</summary>
[Collection("GameText")]
public sealed class VillageTellingTests
{
    private static readonly string s_name = VillageNames.Of(0UL, PointOfInterestKind.RiverVillage, 100, 100);

    [Theory]
    [InlineData(1270f, 300f, 200f, 1076f, 314f)] // an arrow at the right edge
    [InlineData(8f, 300f, 200f, 4f, 314f)] // at the left edge
    [InlineData(640f, 712f, 200f, 540f, 688f)] // at the bottom edge
    [InlineData(640f, 100f, 200f, 540f, 114f)] // with room on every side
    public void LabelOrigin_AnArrowByAnEdge_HoldsBothLinesInside(float arrowX, float arrowY, float width, float x, float y) =>
        WayArrowsElement.LabelOrigin(new Vector2(arrowX, arrowY), width, 1280, 720).Should().Be(new Vector2(x, y));

    [Fact]
    public void ANameNear_AVillageNobodyHasSeen_IsNone_AndAFarOneIsNotNear()
    {
        (ExploredMap map, ExploredMapData data) = Map();
        KnownVillages known = new(map);
        known.NameNear(100, 100).Should().BeNull("nothing but the explored map is asked");

        data.AddPoi(100 + KnownVillages.NearTiles + 1, 100, MapLandmarkKind.RiverVillage);
        data.AddPoi(101, 100, MapLandmarkKind.CaveEntrance);
        known.NameNear(100, 100).Should().BeNull();

        data.AddPoi(100, 100, MapLandmarkKind.RiverVillage);
        known.NameNear(100 + KnownVillages.NearTiles, 100).Should().NotBeNull();
    }

    [Fact]
    public void AWaystone_NearAKnownVillage_SaysSoAndKeepsTheNameItWasGiven()
    {
        string near = WaystoneModalWidget.PlaceOf("overworld", BiomeKind.LushPlains, s_name);
        near.Should().Contain(GameText.Format("village_place.near", new TextArg("village", s_name)));
        near.Should().NotContain(GameText.Get(GameText.BiomeKey(BiomeKind.LushPlains)));

        WaystoneModalWidget.PlaceOf("overworld", BiomeKind.LushPlains, null)
            .Should().Contain(GameText.Get(GameText.BiomeKey(BiomeKind.LushPlains)));
        WaystoneDestinationNames.Of(WaystoneDestinationKind.Waystone, "Old Mill").Should().Be("Old Mill");
    }

    [Theory]
    [InlineData(SystemNoticeKind.WanderingTraderArrived, "12")]
    [InlineData(SystemNoticeKind.WanderingTraderLeaving, "12")]
    [InlineData(SystemNoticeKind.WanderingTraderLeaving, "0")]
    public void ATraderNotice_NamesAKnownVillage_AndKeepsItsNumbers(SystemNoticeKind kind, string minutes)
    {
        (ExploredMap map, ExploredMapData data) = Map();
        KnownVillages known = new(map);
        ChatLine line = new() { Channel = ChatChannel.System, NoticeKind = kind, Args = ["100", "100", minutes] };
        ChatLineFormatter.FormatNotice(line, known).Should().NotContain(s_name);

        data.AddPoi(100, 100, MapLandmarkKind.RiverVillage);
        ChatLineFormatter.FormatNotice(line, known).Should().Contain(s_name).And.Contain("(100, 100)").And.NotContain("{");
    }

    [Fact]
    public void AChatRow_IsBuiltAgain_WhenItsVillageBecomesKnown()
    {
        (ExploredMap map, ExploredMapData data) = Map();
        ChatPanelState state = new();
        state.Log.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.WanderingTraderArrived, Args = ["100", "100"] }, ChatTab.All);
        ChatLogPainter painter = new(state) { Villages = new KnownVillages(map) };
        painter.EnsureRows(static text => text.Length, 1000f);
        painter.Rows[0].Display.Should().NotContain(s_name);

        data.AddPoi(100, 100, MapLandmarkKind.RiverVillage);
        painter.EnsureRows(static text => text.Length, 1000f);
        painter.Rows[0].Display.Should().Contain(s_name);
    }

    [Theory]
    [InlineData(QuestMarkerKind.Area, true)]
    [InlineData(QuestMarkerKind.Cave, true)]
    [InlineData(QuestMarkerKind.Portal, false)]
    [InlineData(QuestMarkerKind.Npc, false)]
    public void AQuestMark_OfAnAreaOrACave_SaysWhatItLiesNear(QuestMarkerKind kind, bool says)
    {
        QuestMarkText text = new();
        QuestMarker marker = new(100, 100, kind, BiomeKind.LushPlains);

        text.Describe(in marker, s_name).Contains(s_name, System.StringComparison.Ordinal).Should().Be(says);
        text.Describe(in marker).Should().NotContain(s_name);
    }

    private static (ExploredMap Map, ExploredMapData Data) Map()
    {
        ExploredMap map = new(string.Empty);
        ExploredMapData data = new();
        map.Chunks.Start(data, savedComing: false);
        return (map, data);
    }
}
