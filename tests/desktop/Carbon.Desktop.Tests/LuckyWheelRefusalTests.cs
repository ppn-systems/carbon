// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Economy.LuckyWheel;
using Carbon.App.Hud.ItemCells.Cards;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.Contracts.Adventures.LuckyWheel;
using Carbon.Contracts.Common;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A spin the server refuses names what the asked number of spins needs.</summary>
[Collection("GameText")]
public sealed class LuckyWheelRefusalTests : IDisposable
{
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _geometry;
    private readonly NineSliceUiSkin _skin;
    private readonly Texture2D _texture;
    private readonly BitmapFont _font;
    private readonly GameFontSet _fonts;

    public LuckyWheelRefusalTests()
    {
        _sprites = new SpriteBatch(_device);
        _geometry = new GeometryBatch(_device);
        _skin = NineSliceUiSkin.Load(_device, TestMachine.Resources);
        _texture = new Texture2D(_device.Gl, _device.StateCache, 16, 16);
        BitmapFontAtlas atlas = new(_texture);
        atlas.AddGlyph(new FontGlyph(' ', new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        _font = new BitmapFont("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
        _fonts = new GameFontSet(_font);
    }

    public void Dispose()
    {
        _fonts.Dispose();
        _font.Dispose();
        _texture.Dispose();
        _skin.Dispose();
        _geometry.Dispose();
        _sprites.Dispose();
        _device.Dispose();
    }

    [Theory]
    [InlineData(LuckyWheelError.InsufficientTickets, "lucky_wheel.err_insufficient_tickets", "cost")]
    [InlineData(LuckyWheelError.InventoryFull, "lucky_wheel.err_inventory_full", "slots")]
    public async Task StatusLine_WhenTheServerRefusesATenSpin_NamesTen(LuckyWheelError error, string key, string argument)
    {
        ILocalizer previous = GameText.Current;
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!));
        _ = localizer.SetLanguage("en");
        GameText.Current = localizer;
        try
        {
            SyncedItemCatalog items = new();
            SubstituteWorldSession world = new();
            await using (world.ConfigureAwait(true))
            {
                world.Inner.Items.Returns(items);
                world.Inventory[0] = new ItemSlot(items.Rules.LuckyWheel.TicketItemId, 10);
                LuckyWheelModalWidget widget = new(world, world, world, world.LuckyWheel, new ItemCardFactory(world, world));
                widget.OnOpened(world.LuckyWheel);
                LuckyWheelSpin spin = new();
                spin.Reset(world.LuckyWheel);
                RectangleF multi = LuckyWheelLayout.For(1280, 720).SpinMany;
                widget.TryHandleClick(world, world, world.LuckyWheel, new Vector2(multi.X + 4f, multi.Y + 4f), 1280, 720, out _)
                    .Should().Be(LuckyWheelModalWidget.ActionKind.SpinMulti);

                world.Inner.LuckyWheel.LastResult.Returns(new LuckyWheelOutcomeView(OpStatus.Conflict, error, 0, []));
                world.Inner.LuckyWheel.ResultSerial.Returns(1U);
                HudWindowFrame frame = new(
                    null, _sprites, _geometry, _skin, _fonts, Matrix4x4.Identity, Matrix4x4.Identity, 1280, 720, null, 0f, 1f);
                widget.Render(in frame, pointerDown: false);

                // The same request and answer, read by the status line.
                spin.ClearForRequest((byte)items.Rules.LuckyWheel.MultiSpinCount);
                world.Inner.LuckyWheel.ResultSerial.Returns(2U);
                spin.Advance(world.LuckyWheel, items.Rules.LuckyWheel, 0f);
                new LuckyWheelStatus().Resolve(world, items.Rules.LuckyWheel, spin, pending: false).Text
                    .Should().Be(GameText.Format(key, new TextArg(argument, 10)));
            }
        }
        finally
        {
            GameText.Current = previous;
        }
    }
}
