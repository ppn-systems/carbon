// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Items.Definitions;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Every catalog item's card fits a 1280x720 canvas beside the cell it is about, in both languages.</summary>
[Collection("GameText")]
public sealed class ItemCardFitTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly Texture2D _texture;
    private readonly BitmapFont _font;
    private readonly GameFontSet _fonts;

    public ItemCardFitTests()
    {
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
        _device.Dispose();
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public async Task EveryItemsCard_StaysOnScreen_AndOffItsCell(string language)
    {
        string previous = GameText.Current.Language;
        RecordingWorldSession world = new();
        try
        {
            GameText.Current.SetLanguage(language).Should().BeTrue();
            ItemCard card = new();
            ItemCardLayout layout = new();
            foreach (ItemCatalogEntry entry in world.Items.Rules.ItemCatalog.All)
            {
                ItemSlot item = new(entry.Id, 1, Durability: 100f, UpgradeLevel: 10);
                card.Fill(world.Items, world.Foods, in item, -1, default, -1);
                layout.Measure(card.Content, _fonts);

                foreach (RectangleF cell in (RectangleF[])[new(20f, 20f, 56f, 56f), new(612f, 332f, 56f, 56f), new(1200f, 640f, 56f, 56f)])
                {
                    RectangleF box = CardPlacement.Place(new Vector2(ItemCardLayout.Width, layout.Height), in cell, Width, Height);

                    box.Height.Should().BeLessThanOrEqualTo(Height - (CardPlacement.Margin * 2f), $"{entry.Id} in {language} is too tall");
                    (box.X >= 0f && box.Y >= 0f && box.Right <= Width && box.Bottom <= Height).Should().BeTrue($"{entry.Id} leaves the screen");
                    (box.Right <= cell.X || box.X >= cell.Right || box.Bottom <= cell.Y || box.Y >= cell.Bottom).Should().BeTrue($"{entry.Id} covers its cell");
                }
            }
        }
        finally
        {
            GameText.Current.SetLanguage(previous);
            await world.DisposeAsync();
        }
    }
}
