// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Carbon.App.Abstractions.Configuration.Input;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Configuration;
using Carbon.Testing;
using NSubstitute;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The only part of <see cref="SettingsPagesBaselineTests"/> that knows how the settings pages are built: it opens a page,
/// draws it, reads its keyboard stops and tells what a click changed. What the tests expect does not depend on it.
/// </summary>
internal sealed class SettingsPagesStage : IDisposable
{
    public const int Width = 1280;
    public const int Height = 720;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-settings-pages-{Guid.NewGuid():N}");
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _geometry;
    private readonly NineSliceUiSkin _skin;
    private readonly BitmapFont _font;
    private readonly Dictionary<(int, int), char> _glyphs = [];

    public SettingsPagesStage()
    {
        _ = Directory.CreateDirectory(_dir);
        _sprites = new SpriteBatch(_device);
        _geometry = new GeometryBatch(_device);
        _skin = NineSliceUiSkin.Load(_device, TestMachine.Resources);
        _font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(GameText.Current.Locales[0]));
        for (int code = 32; code < 0x1F00; code++)
        {
            if (TestFonts.TryGetOwnGlyph(_font, code, out FontGlyph glyph))
            {
                _ = _glyphs.TryAdd(((int)MathF.Round(glyph.Bounds.X), (int)MathF.Round(glyph.Bounds.Y)), (char)code);
            }
        }
    }

    public string PathOf(string file) => Path.Combine(_dir, file);

    public void Dispose()
    {
        _skin.Dispose();
        _geometry.Dispose();
        _sprites.Dispose();
        _font.Dispose();
        _device.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    /// <summary>The window the display rows act on, with what it was told.</summary>
    public static IGameWindow Window()
    {
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(Width);
        window.Height.Returns(Height);
        window.DisplayMode.Returns(WindowDisplayMode.Windowed);
        window.IsVSyncEnabled.Returns(true);
        window.FrameCap.Returns(0);
        return window;
    }

    /// <summary>What a test compares a page's pixels with: every text read back, and a digest of everything drawn.</summary>
    public string Read(Action<SpriteBatch, NineSliceUiSkin> drawSkin, Action<GeometryBatch, BitmapFont> drawGeometry, Action<SpriteBatch, BitmapFont> drawText)
    {
        StringBuilder all = new();
        _sprites.Begin();
        drawSkin(_sprites, _skin);
        List<(RectangleF Bounds, uint Color, Vector2 Uv, Graphics.OpenGL.Abstractions.ITexture Texture)> skin = BatchContents.Sprites(_sprites);
        _sprites.End();
        _ = all.Append("skin ").Append(skin.Count).Append(' ').AppendLine(Digest(skin.Select(static s => Line(s.Bounds, s.Color, s.Uv))));

        _geometry.Begin();
        drawGeometry(_geometry, _font);
        List<string> shapes = [];
        foreach (Graphics.Batching.Vertices.VertexColor vertex in BatchContents.Vertices(_geometry))
        {
            shapes.Add(string.Create(CultureInfo.InvariantCulture, $"{vertex.Position.X:0.0},{vertex.Position.Y:0.0},{vertex.Color:x8}"));
        }

        _geometry.End();
        _ = all.Append("shapes ").Append(shapes.Count).Append(' ').AppendLine(Digest(shapes));

        _sprites.Begin();
        drawText(_sprites, _font);
        List<(RectangleF Bounds, uint Color, Vector2 Uv, Graphics.OpenGL.Abstractions.ITexture Texture)> text = BatchContents.Sprites(_sprites);
        _sprites.End();
        _ = all.Append("text ").Append(text.Count).Append(' ').AppendLine(Digest(text.Select(static s => Line(s.Bounds, s.Color, s.Uv))));
        this.AppendWords(all, text);
        return all.ToString();
    }

    public static string Rects(IEnumerable<RectangleF> rects) => string.Join(
        ' ',
        rects.Select(static r => string.Create(CultureInfo.InvariantCulture, $"[{r.X:0},{r.Y:0},{r.Width:0},{r.Height:0}]")));

    public static Vector2 Center(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    /// <summary>Every preference of <paramref name="settings"/> by name, to tell what a click changed.</summary>
    public static Dictionary<string, string> Values(UiSettings settings)
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal)
        {
            ["language"] = settings.General.Language,
            ["language_shown"] = GameText.Current.Language,
            ["minimap"] = settings.Display.ShowMinimap.ToString(),
            ["ping"] = settings.Display.ShowPing.ToString(),
            ["debug"] = settings.Display.ShowDebug.ToString(),
            ["combat_numbers"] = settings.Display.ShowCombatNumbers.ToString(),
            ["realm_titles"] = settings.Display.ShowRealmTitles.ToString(),
            ["screen_shake"] = settings.Display.ScreenShake.ToString(),
            ["reduce_flashes"] = settings.Display.ReduceFlashes.ToString(),
            ["reduce_motion"] = settings.Display.ReduceMotion.ToString(),
            ["zoom"] = settings.Display.CameraZoomPreset.ToString(CultureInfo.InvariantCulture),
            ["quality"] = settings.Display.GraphicsQuality?.ToString() ?? "auto",
            ["pixel_art"] = settings.Display.PixelArtMode.ToString(),
            ["pixel_scale"] = settings.Display.PixelScaleChoice?.ToString(CultureInfo.InvariantCulture) ?? "auto",
            ["ui_scale"] = settings.Display.UiScaleChoice?.ToString(CultureInfo.InvariantCulture) ?? "auto",
            ["master"] = settings.Audio.MasterVolume.ToString(CultureInfo.InvariantCulture),
            ["music_volume"] = settings.Audio.MusicVolume.ToString(CultureInfo.InvariantCulture),
            ["sfx"] = settings.Audio.SfxVolume.ToString(CultureInfo.InvariantCulture),
            ["ambience"] = settings.Audio.AmbienceVolume.ToString(CultureInfo.InvariantCulture),
            ["ui_volume"] = settings.Audio.UiVolume.ToString(CultureInfo.InvariantCulture),
            ["music"] = settings.Audio.MusicEnabled.ToString(),
            ["mute_all"] = settings.Audio.MuteAll.ToString(),
            ["mute_unfocused"] = settings.Audio.MuteWhenUnfocused.ToString(),
            ["combat_music"] = settings.Audio.CombatMusic.ToString(),
            ["device"] = settings.Audio.AudioDevice,
        };
        for (int i = 0; i < KeyBindings.ActionCount; i++)
        {
            values["key." + KeyBindings.Id((GameAction)i)] = settings.Keys.Bindings[(GameAction)i].ToSetting();
        }

        return values;
    }

    public static UiSettings Load(string path) => SettingsFiles.Load(path);

    public static string Changes(Dictionary<string, string> before, Dictionary<string, string> after) => string.Join(
        ' ',
        after.Where(pair => before[pair.Key] != pair.Value).Select(static pair => $"{pair.Key}={pair.Value}"));

    public static string WindowCalls(IGameWindow window)
    {
        List<string> calls = [];
        foreach (NSubstitute.Core.ICall call in window.ReceivedCalls())
        {
            string name = call.GetMethodInfo().Name;
            if (name.StartsWith("set_", StringComparison.Ordinal))
            {
                calls.Add($"{name[4..]}={call.GetArguments()[0]}");
            }
            else if (name == nameof(IGameWindow.SetDisplayMode))
            {
                calls.Add($"DisplayMode={call.GetArguments()[0]}");
            }
        }

        return string.Join(' ', calls);
    }

    private static string Line(RectangleF b, uint color, Vector2 uv) =>
        string.Create(CultureInfo.InvariantCulture, $"{b.X:0.0},{b.Y:0.0},{b.Width:0.0},{b.Height:0.0},{color:x8},{uv.X:0.0000},{uv.Y:0.0000}");

    private static string Digest(IEnumerable<string> lines) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', lines))))[..16];

    // The glyphs in the order drawn, without the outline copies: a jump starts a new text.
    private void AppendWords(StringBuilder all, List<(RectangleF Bounds, uint Color, Vector2 Uv, Graphics.OpenGL.Abstractions.ITexture Texture)> sprites)
    {
        const uint rgb = 0x00FFFFFF; // Packed as 0xAABBGGRR.
        uint outline = UiPalette.TextOutline.PackedValue & rgb;
        StringBuilder word = new();
        RectangleF last = default;
        foreach ((RectangleF bounds, uint color, Vector2 uv, Graphics.OpenGL.Abstractions.ITexture texture) in sprites)
        {
            // The edge of a letter, whatever it has faded to.
            if ((color & rgb) == outline || !ReferenceEquals(texture, _font.Texture))
            {
                continue;
            }

            bool jump = word.Length > 0 && (bounds.X < last.X || bounds.X > last.Right + 24f || MathF.Abs(bounds.Y - last.Y) > 12f);
            if (jump)
            {
                _ = all.AppendLine(word.ToString());
                word.Clear();
            }

            if (word.Length == 0)
            {
                _ = word.Append(CultureInfo.InvariantCulture, $"  {bounds.X:0},{bounds.Y:0} ");
            }
            else if (bounds.X > last.Right + 3f)
            {
                _ = word.Append(' ');
            }

            (int, int) key = ((int)MathF.Round(uv.X * texture.Width), (int)MathF.Round(uv.Y * texture.Height));
            _ = word.Append(_glyphs.TryGetValue(key, out char c) ? c : '?');
            last = bounds;
        }

        if (word.Length > 0)
        {
            _ = all.AppendLine(word.ToString());
        }
    }
}
