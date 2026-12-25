// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Items.Definitions;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Items.Containers;
using Carbon.Items.Catalog;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Carbon.Testing;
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
        // Every Latin and Vietnamese letter at half the size, about what the game's face averages, so long lines wrap.
        for (char c = ' '; c <= '\u1EF9'; c++)
        {
            atlas.AddGlyph(new FontGlyph(c, new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        }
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
                ItemSlot item = Loaded(world.Items.Rules, entry.Id);
                card.Fill(world.Items, world.Foods, in item, -1, [item], -1);
                layout.Measure(card.Content, _fonts);
                layout.NameHeight.Should().BeGreaterThan(0f);
                _fonts.Ui.MeasureString(card.Content.Name, layout.NameWidth, wordWrap: true, UiMetrics.TitleScale).Height
                    .Should().BeLessThanOrEqualTo(layout.NameHeight + 1f, $"{entry.Id}'s name is cut in {language}");
                card.Content.Rows.Should().NotContain(
                    row => row.Value == "0" || row.Value == "+0" || row.Value == "0%" || row.Value == "+0%", $"{entry.Id} shows a zero in {language}");

                foreach (RectangleF cell in (RectangleF[])[new(20f, 20f, 56f, 56f), new(612f, 332f, 56f, 56f), new(1200f, 640f, 56f, 56f)])
                {
                    // Beside the cell on the side a card takes by itself, so only the rectangle's name sends the card elsewhere.
                    RectangleF named = new(cell.X > 640f ? cell.X - 48f : cell.Right + 4f, cell.Y, 44f, cell.Height);
                    RectangleF box = CardPlacement.Place(new Vector2(ItemCardLayout.Width, layout.Height), in cell, Width, Height, in named);
                    (box.Right <= named.X || box.X >= named.Right || box.Bottom <= named.Y || box.Y >= named.Bottom)
                        .Should().BeTrue($"{entry.Id} covers a rectangle the window named");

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

    // The most one card can say of this item: +10, every enchantment line it can hold and both sockets filled.
    private static ItemSlot Loaded(ItemRules rules, uint itemId)
    {
        ItemEnchantments lines = default;
        ReadOnlySpan<EnchantDefinition> all = rules.Enchantments.All;
        for (int i = 0; i < all.Length && lines.Count < ItemEnchantments.MaxLines; i++)
        {
            _ = lines.TryAppend(new EnchantLine(all[i].Id, 1), out lines);
        }

        ItemSockets sockets = default(ItemSockets).With(0, Gem.Of(GemKind.Ruby, 3)).With(1, Gem.Of(GemKind.Sapphire, 3));
        return new ItemSlot(itemId, 1, Durability: 100f, UpgradeLevel: 10, Enchantments: lines, Sockets: sockets);
    }
}
