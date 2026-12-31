// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Contracts.Items.Traders;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Gameplay.Input.WorldPresses;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Inventory.Catalog;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A wheel turn over a window that scrolls reaches it through the router that gets the wheel in play.</summary>
public sealed class WindowWheelTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly MultiplayerSession _config = new(new ServerOptions(), new PathOptions());
    private readonly SubstituteWorldSession _social = new();
    private readonly HudUiState _state = new();
    private readonly UiScaleState _ui = new(() => null);
    private HudOverlayRenderer? _built;

    public WindowWheelTests()
    {
        _config.Feature<GameConfigSession>().Apply(ShippedConfig.Catalog("items", "food", "recipes", "enhancement", "monsters", "progression"));
        _social.Social = Substitute.For<ISocialSession>();
    }

    public void Dispose()
    {
        _built?.Dispose();
        _ui.Dispose();
        _config.DisposeAsync().AsTask().GetAwaiter().GetResult();
        ((IAsyncDisposable)_social).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Theory]
    [InlineData("crafting")]
    [InlineData("forge")]
    [InlineData("creative catalogue")]
    [InlineData("trade")]
    [InlineData("social")]
    [InlineData("codex")]
    [InlineData("world map")]
    public void WheelTurnedTowardThePlayer_MovesTheWindowsList(string window)
    {
        IWorldSession session = window == "social" ? _social : _config;
        (Vector2 over, Func<float> position) = this.Open(window);
        float before = position();
        WheelInput wheel = new(session, this.Hud);

        wheel.Handle(1, over, Width, Height);

        position().Should().BeGreaterThan(before, "the list scrolls down, and the map zooms out");
    }

    // A window that can scroll but takes no wheel is a list the mouse cannot move.
    [Fact]
    public void EveryWindowWithSomethingToScroll_TakesTheWheel()
    {
        const BindingFlags Own = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        static bool Scrolls(Type type) => type.GetMethods(Own).Any(m => m.Name.Contains("Scroll", StringComparison.Ordinal) && !m.IsSpecialName);

        static bool Overrides(Type type) => type.GetMethods(Own).Any(m => m.Name == "HandleWheel");

        IEnumerable<Type> windows = typeof(HudOverlayRenderer).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && (t.IsSubclassOf(typeof(HudWindow)) || t.IsSubclassOf(typeof(HudPlayerTab))));
        string[] deaf = [.. windows
            .Where(t => (Scrolls(t) || t.GetFields(Own).Any(f => f.FieldType.Name.EndsWith("Widget", StringComparison.Ordinal) && Scrolls(f.FieldType))) && !Overrides(t))
            .Select(t => t.Name)];

        deaf.Should().BeEmpty();
    }

    private HudOverlayRenderer Hud => _built ?? throw new InvalidOperationException("no window was opened");

    private static Vector2 Centre(in RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    private static T WidgetOf<T>(object window) =>
        (T)window.GetType().GetField("_widget", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;

    private (Vector2 Over, Func<float> Position) Open(string window)
    {
        // A window holds the ports of the session its HUD was built over.
        IWorldSession session = window == "social" ? _social : _config;
        _built = new HudOverlayRenderer(session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, PlayerFiles.InMemory()), Substitute.For<IVectorArtLibrary>(), _state, _ui);
        Vector2 middle = new(Width * 0.5f, Height * 0.5f);
        switch (window)
        {
            case "crafting":
                this.Hud.PlayerWindow.ActiveTab = PlayerModalTab.Crafting;
                this.Hud.State.Windows.Open(this.Hud.PlayerWindow);
                CraftingModalWidget crafting = WidgetOf<CraftingModalWidget>(this.Hud.CraftingTab);
                // A list knows how far it can turn once the window has looked at the world.
                crafting.CollectFocus(new HudFocusTargets(), _config, Width, Height);
                return (middle, () => crafting.Browser.List.Range.First);
            case "forge":
                this.Hud.State.Windows.Open(this.Hud.ForgeWindow);
                ForgeAnvilModalWidget forge = WidgetOf<ForgeAnvilModalWidget>(this.Hud.ForgeWindow);
                this.FillBagWithSwords();
                _ = forge.ResolveTargetSlot();
                return (middle, () => forge.Gear.Range.First);
            case "creative catalogue":
                this.Hud.PlayerWindow.ActiveTab = PlayerModalTab.Inventory;
                this.Hud.State.Windows.Open(this.Hud.PlayerWindow);
                _state.IsCreativeMode = true;
                _ = this.Hud.InventoryTab.Creative.GetFilteredItems(_config.Items.Rules.ItemCatalog);
                PlayerModalLayout layout = InventoryModalLayout.Compute(Width, Height, showCreativeCatalog: true);
                return (Centre(CreativeCatalogLayout.GetCatalogAreaRect(in layout)), () => this.Hud.InventoryTab.Creative.ScrollRow);
            case "trade":
                this.Hud.TradeWindow.Show(new TraderView(
                    1UL, TraderKind.None, 0L, DateTimeOffset.UnixEpoch,
                    [.. Enumerable.Repeat(new TraderOfferWire { ItemId = 1, UnitPrice = 1 }, 40)], [], CanRepair: false));
                return (middle, () => this.Hud.TradeWindow.StockScrollOffset);
            case "social":
                _social.Social.Snapshot.Returns(SocialSnapshot.Empty with { BlockedPlayers = [.. Enumerable.Range(0, 30).Select(i => $"player{i}")] });
                this.Hud.SocialWindow.Open(SocialTab.Blocked);
                RectangleF social = SocialModalLayout.WindowRect(Width, Height);
                RectangleF list = BlockedLayout.For(SocialModalLayout.ContentRect(social)).List;
                SocialModalWidget widget = (SocialModalWidget)this.Hud.SocialWindow.GetType()
                    .GetField("_widget", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(this.Hud.SocialWindow)!;

                // The window learns whose lists it shows from the first click on it; the title does nothing else.
                IWorldSession self = _social;
                HudWindowInput title = new(new Vector2(social.X + 24f, social.Y + 12f), Width, Height, LeftPressed: true);
                this.Hud.Input.DeliverInput(self, in title);
                return (Centre(list), () => widget.Blocked.List.Range.First);
            case "codex":
                this.Hud.CodexWindow.Open();
                this.Hud.CodexWindow.State.ActiveTab = CodexModalTab.Bestiary;
                return (middle, () => this.Hud.CodexWindow.State.BestiaryScroll.First);
            default:
                this.Hud.State.Windows.Open(this.Hud.WorldMapWindow);
                return (Centre(WorldMapLayout.Compute(Width, Height).MapViewport), () => this.Hud.WorldMapWindow.Map.Camera.Radius);
        }
    }

    private void FillBagWithSwords()
    {
        InventorySession inventory = _config.Parts.Carried.Inventory;
        for (int slot = 0; slot < PlayerInventoryLayout.BagLimit; slot++)
        {
            using InventorySlotChangedEvent change = new() { Slot = new ItemSlotWire { SlotIndex = (ushort)slot, Stack = new ItemStackWire { ItemId = (ushort)StarterGameCatalog.IronSword, Quantity = 1, Durability = 10f } } };
            inventory.OnSlotChanged(change);
        }
    }
}
