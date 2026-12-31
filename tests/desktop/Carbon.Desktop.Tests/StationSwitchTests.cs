// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Economy.Repair;
using Carbon.Desktop.Hud.Economy.Stations;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Economy.Vendor;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Crafting;
using Carbon.Maps.Building;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The switch between a station's windows: which it offers, where it stands, and which place repair opens at.</summary>
[Collection(GameTextGroup.Name)]
public sealed class StationSwitchTests
{
    private const int Width = 1280;
    private const int Height = 720;

    [Theory]
    [InlineData(true, 3, 3, true, true, true)]
    [InlineData(false, 2, 0, true, false, true)]
    [InlineData(false, 0, 3, false, false, true)]
    [InlineData(false, 0, 0, false, false, false)]
    public void Of_APlace_OffersTheWindowsItServes(bool forge, int bench, int smith, bool craft, bool enhance, bool repair)
    {
        IWorldEconomyView world = Near(forge, bench, smith);

        StationOffer offer = StationScreens.Read(world, StationScreen.Craft);

        offer.Should().Be(new StationOffer(craft, enhance, repair));
    }

    [Fact]
    public void Of_AnAnvilBesideABlacksmith_OffersAllThreeAsASwitch() => StationScreens.Read(Near(true, 3, 3), StationScreen.Craft).Count.Should().Be(3);

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void Button_OfEverySwitch_StaysClearOfTheCloseCross(int count)
    {
        RectangleF window = new(100f, 50f, 720f, 500f);
        RectangleF close = UiWindowFrame.CloseRect(in window);

        for (int i = 0; i < count; i++)
        {
            RectangleF button = StationSwitchLayout.Button(in window, i, count);
            (close.X - (button.X + button.Width)).Should().BeGreaterThanOrEqualTo(StationSwitchLayout.ClearOfClose);
            button.Y.Should().BeGreaterThanOrEqualTo(window.Y);
            if (i > 0)
            {
                button.Overlaps(StationSwitchLayout.Button(in window, i - 1, count)).Should().BeFalse();
            }
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void Titles_BesideAFullSwitch_AreWhole(string code)
    {
        string previous = GameText.Current.Language;
        try
        {
            _ = GameText.Initialize(code);
            LocaleInfo locale = GameText.Current.Locales.Single(info => info.Code == code);
            using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(locale), 1f);
            StationOffer all = new(true, true, true);

            PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(Width, Height);
            RectangleF crafting = PlayerModalTabs.WindowRect(in layout);
            float craftingRoom = CraftingModalLayout.GetCountRect(in layout, StationSwitchLayout.Left(in crafting, in all)).X
                - layout.ContentX - UiMetrics.Space2;
            foreach (CraftingStation station in (CraftingStation[])[CraftingStation.Forge, CraftingStation.Workbench, CraftingStation.Stove, CraftingStation.Alchemy])
            {
                string title = GameText.Format("craft.title_at", new TextArg("station", GameText.Get(CraftingStationNames.Key(station))));
                TitleWidth(font, title).Should().BeLessThanOrEqualTo(craftingRoom, title);
            }

            string count = new CraftingText().Count(999, 999);
            font.MeasureString(count, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width.Should().BeLessThanOrEqualTo(
                CraftingModalLayout.GetCountRect(in layout, StationSwitchLayout.Left(in crafting, in all)).Width, count);

            (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
            RectangleF forge = ForgeAnvilLayout.GetWindowRect(ox, oy);
            TitleWidth(font, GameText.Get("forge.title")).Should()
                .BeLessThanOrEqualTo(StationSwitchLayout.Left(in forge, in all) - ox - (UiMetrics.WindowInset * 2f));

            (float rx, float ry) = RepairLayout.Origin(Width, Height);
            RectangleF repair = RepairLayout.Window(rx, ry);
            TitleWidth(font, GameText.Get("repair.title")).Should()
                .BeLessThanOrEqualTo(StationSwitchLayout.Left(in repair, in all) - rx - (UiMetrics.WindowInset * 2f));
        }
        finally
        {
            _ = GameText.Current.SetLanguage(previous);
        }
    }

    [Theory]
    [InlineData(3, 3, RepairVenue.Station, true)]
    [InlineData(3, 0, RepairVenue.Station, false)]
    [InlineData(0, 3, RepairVenue.Blacksmith, false)]
    [InlineData(0, 0, RepairVenue.Station, false)]
    public void Best_PrefersTheFreeStationInReach(int bench, int smith, RepairVenue venue, bool both)
    {
        IWorldEconomyView world = Near(false, bench, smith);

        RepairPlaces.Best(world).Should().Be(venue);
        RepairPlaces.HasBoth(world).Should().Be(both);
    }

    [Theory]
    [InlineData(StationScreen.Enhance, true)]
    [InlineData(StationScreen.Craft, false)]
    public void Read_PastTheTalkReach_KeepsTheForgeOnlyUnderItsOpenWindow(StationScreen shown, bool forge)
    {
        IWorldEconomyView world = Substitute.For<IWorldEconomyView>();
        world.IsNearForgeStation(Arg.Any<float>()).Returns(call => call.Arg<float>() > InteractionReach.TalkPx);

        StationScreens.Read(world, shown).Enhance.Should().Be(forge);
    }

    [Theory]
    [InlineData(RepairVenue.Blacksmith, 0, false, "repair.venue.none")]
    [InlineData(RepairVenue.Blacksmith, 0, true, "repair.venue.no_blacksmith")]
    [InlineData(RepairVenue.Station, 0, false, "repair.venue.none")]
    [InlineData(RepairVenue.Blacksmith, 4, false, "repair.venue.blacksmith")]
    public void VenueLineKey_SaysWhereTheWindowWorks(RepairVenue venue, int tier, bool station, string key) =>
        RepairPlaces.VenueLineKey(new SyncedItemCatalog().Rules.Repair, venue, tier, station).Should().Be(key);

    private static IWorldEconomyView Near(bool forge, int bench, int smith)
    {
        IWorldEconomyView world = Substitute.For<IWorldEconomyView>();
        world.IsNearForgeStation(Arg.Any<float>()).Returns(forge);
        world.GetRepairStationTier(RepairVenue.Station).Returns(bench);
        world.GetRepairStationTier(RepairVenue.Blacksmith).Returns(smith);
        return world;
    }

    private static float TitleWidth(BitmapFont font, string title) =>
        font.MeasureString(title, TextLayoutOptions.Default, UiMetrics.TitleScale).Width;
}
