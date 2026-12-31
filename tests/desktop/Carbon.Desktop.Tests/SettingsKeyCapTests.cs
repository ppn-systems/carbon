// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Settings.Pages;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A long key name stays inside its cap on the controls page.</summary>
[Collection("GameText")]
public sealed class SettingsKeyCapTests : IDisposable
{
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly Texture2D _atlasTexture;
    private readonly BitmapFont _font;

    public SettingsKeyCapTests()
    {
        _sprites = new SpriteBatch(_device);
        _atlasTexture = new Texture2D(_device.Gl, _device.StateCache, 16, 16);
        BitmapFontAtlas atlas = new(_atlasTexture);
        for (char c = ' '; c <= '~'; c++)
        {
            atlas.AddGlyph(new FontGlyph(c, new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        }

        _font = new BitmapFont("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
    }

    public void Dispose()
    {
        _font.Dispose();
        _atlasTexture.Dispose();
        _sprites.Dispose();
        _device.Dispose();
    }

    [Theory]
    [InlineData(InputKey.KeypadDecimal)]
    [InlineData(InputKey.KeypadMultiply)]
    [InlineData(InputKey.NumLock)]
    public void Cap_GrowsToHoldALongKeyName(InputKey key)
    {
        KeyBindings keys = new();
        _ = keys.Assign(GameAction.Hotbar1, InputBinding.Of(key));
        SettingsKeyList page = new();
        GameText.UseKeys(keys);

        _sprites.Begin(DepthSortMode.Immediate);
        page.DrawText(_sprites, _font, new KeyCapture(), 0f, 0f, UiPalette.TextOutline);
        _sprites.End();

        RectangleF cap = page.CapRect(0f, 0f, GameAction.Hotbar1);
        cap.Width.Should().BeGreaterThanOrEqualTo(UiKeyCap.Measure(_font, GameText.KeyName(GameAction.Hotbar1)));
        cap.Right.Should().BeLessThan(SettingsModalLayout.GetControlRowRect(0f, 0f, GameAction.Hotbar1).Right);
        GameText.UseKeys(new KeyBindings());
    }
}
