// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Inventory.Bags;
using Carbon.Desktop.Hud.Inventory.Catalog;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Cards follow the keyboard's control as they follow the pointer, and none shows while a stack is carried.</summary>
public sealed class InventoryCardFocusTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const int BagSlot = 9;

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _geometry;
    private readonly NineSliceUiSkin _skin;
    private readonly Texture2D _texture;
    private readonly BitmapFont _font;
    private readonly GameFontSet _fonts;
    private readonly SubstituteWorldSession _world = new();
    private readonly SyncedItemCatalog _items = new();
    private readonly HudUiState _state = new();
    private readonly UiScaleState _ui = new(() => null);
    private readonly HudOverlayRenderer _hud;

    public InventoryCardFocusTests()
    {
        _sprites = new SpriteBatch(_device);
        _geometry = new GeometryBatch(_device);
        _skin = NineSliceUiSkin.Load(_device);
        _texture = new Texture2D(_device.Gl, _device.StateCache, 16, 16);
        BitmapFontAtlas atlas = new(_texture);
        atlas.AddGlyph(new FontGlyph(' ', new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        _font = new BitmapFont("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
        _fonts = new GameFontSet(_font);
        _world.Inner.Items.Returns(_items);
        _world.Inner.Skills.Returns(new SyncedSkillCatalog());
        _world.Inventory[BagSlot] = new ItemSlot(StarterGameCatalog.IronSword, 1, Durability: 10f);
        _hud = new HudOverlayRenderer(_world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, PlayerFiles.InMemory()), Substitute.For<IVectorArtLibrary>(), _state, _ui);
        _hud.PlayerWindow.ActiveTab = PlayerModalTab.Inventory;
        _hud.State.Windows.Open(_hud.PlayerWindow);
    }

    public void Dispose()
    {
        _hud.Dispose();
        _ui.Dispose();
        _fonts.Dispose();
        _font.Dispose();
        _texture.Dispose();
        _skin.Dispose();
        _geometry.Dispose();
        _sprites.Dispose();
        _device.Dispose();
        ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void TheHoveredCell_ShowsItsCard_AndNoneWhileAStackIsCarried()
    {
        PlayerModalLayout layout = InventoryModalLayout.Compute(Width, Height, showCreativeCatalog: false);
        RectangleF cell = InventoryModalLayout.GetSlotRect(in layout, BagSlot);
        Vector2 pointer = new(cell.X + (cell.Width * 0.5f), cell.Y + (cell.Height * 0.5f));

        this.Draw(pointer).Width.Should().BePositive();

        _hud.InventoryTab.CarriedSlot = BagSlot + 1;
        this.Draw(pointer).Width.Should().Be(0f);
    }

    [Fact]
    public void TheControlTheKeyboardIsOn_IsWhereWindowsTakeThePointerToBe_UntilTheMouseMoves()
    {
        _hud.Input.MoveFocus(_world.Death, backwards: false, Width, Height);
        RectangleF focused = _hud.Input.FocusedRect!.Value;
        Vector2 resting = new(5f, 5f);

        _hud.Input.WindowPointer(resting).Should().Be(new Vector2(focused.X + (focused.Width * 0.5f), focused.Y + (focused.Height * 0.5f)));

        Vector2 moved = new(300f, 300f);
        _hud.Input.WindowPointer(moved).Should().Be(moved);
    }

    [Theory]
    [InlineData((byte)InventoryButton.Potentials)]
    [InlineData((byte)InventoryButton.Skills)]
    [InlineData((byte)InventoryButton.QuickStack)]
    [InlineData((byte)InventoryButton.Sort)]
    public void ASignTheKeyboardIsOn_GetsItsTipWithoutAMouse(byte button)
    {
        InventoryPage page = _hud.InventoryTab.Widget.PageAt(Width, Height);
        RectangleF sign = InventoryButtons.Rect(in page, (InventoryButton)button);
        for (int i = 0; i < 80 && _hud.Input.FocusedRect != sign; i++)
        {
            _hud.Input.MoveFocus(_world.Death, backwards: false, Width, Height);
        }

        BagSignTips.At(in page, _hud.Input.WindowPointer(mouse: null)).Should().Be((InventoryButton)button);
        BagSignTips.At(in page, _hud.Input.WindowPointer(new Vector2(5f, 5f))).Should().Be((InventoryButton)button, "a resting mouse does not take it away");
    }

    [Fact]
    public void ACarriedStack_StaysUnderThePointer_WhileTheKeyboardIsOnAControl()
    {
        _hud.Input.MoveFocus(_world.Death, backwards: false, Width, Height);
        Vector2 pointer = new(5f, 5f);

        _hud.InventoryTab.CarriedSlot = BagSlot;

        _hud.Input.WindowPointer(pointer).Should().Be(pointer);
    }

    [Fact]
    public void ACatalogWeapon_IsNotComparedWithTheOneInHand()
    {
        _world.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 1, Durability: 10f);
        _state.IsCreativeMode = true;
        PlayerModalLayout layout = InventoryModalLayout.Compute(Width, Height, showCreativeCatalog: true);
        CatalogPointerCard card = new(new CreativeCatalogPanel(_hud.InventoryTab.Creative), _world, new ItemCardFactory(_world, _world));
        ItemCatalogEntry[] items = [.. _hud.InventoryTab.Creative.GetFilteredItems(_items.Rules.ItemCatalog)];
        int sword = Array.FindIndex(items, static item => item.Id == StarterGameCatalog.IronSword);
        sword.Should().BeGreaterThanOrEqualTo(0);
        _hud.InventoryTab.Creative.ScrollRow = sword / CreativeCatalogState.GridColumns;
        RectangleF cell = CreativeCatalogLayout.GetGridSlotRect(in layout, sword - (_hud.InventoryTab.Creative.ScrollRow * CreativeCatalogState.GridColumns));
        Vector2 pointer = new(cell.X + (cell.Width * 0.5f), cell.Y + (cell.Height * 0.5f));
        HudWindowFrame frame = new(
            null, _sprites, _geometry, _skin, _fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, pointer, AnimTime: 5f, TransitionAlpha: 1f);

        card.Draw(in frame, in layout);

        card.Content.IsEmpty.Should().BeFalse();
        card.Content.Compares.Should().BeFalse();
    }

    private RectangleF Draw(Vector2? pointer)
    {
        InventoryModalWidget widget = new(_state, _hud.InventoryTab, _world, new ItemCardFactory(_world, _world));
        HudWindowFrame frame = new(
            null, _sprites, _geometry, _skin, _fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, pointer, AnimTime: 5f, TransitionAlpha: 1f);
        _geometry.Begin(Matrix4x4.Identity);
        int hovered = widget.DrawGeometry(_geometry, _world, _world, null, Width, Height, pointer, 1f, GraphicsQuality.High);
        _geometry.End();
        widget.DrawCard(in frame, hovered);
        return widget.PointerCards.Slot.Bounds;
    }
}
