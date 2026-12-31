// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using NSubstitute;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What the records of the bag and the bench are taken on: a HUD on a GL that keeps what it is handed, fonts whose glyphs
/// differ letter by letter, a world, a stand-in art (so a record does not move with the shipped drawings) and the language
/// the test class sets, one that says every key as itself: that class is in the "GameText" collection. A record holds for
/// the shipped items and recipes: copy the new value from the failure when one of them changes.
/// </summary>
internal sealed class WindowRecordStage : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _geometry;
    private readonly NineSliceUiSkin _skin;
    private readonly List<IDisposable> _fonts = [];
    private readonly GameFontSet _fontSet;
    private readonly UiScaleState _ui = new(() => null);
    private float _time;

    public WindowRecordStage(TimeProvider? time = null, IWorldSession? session = null, Action<SubstituteWorldSession>? arrange = null)
    {
        _device = new GraphicsDevice(FrameRecorder.Create());
        _sprites = new SpriteBatch(_device);
        _geometry = new GeometryBatch(_device);
        _skin = NineSliceUiSkin.Load(_device);
        BitmapFont ui = this.Font();
        BitmapFont numeric = this.Font();
        _fontSet = new GameFontSet(ui, this.Font(), this.Font(), numeric, this.Font(), this.Font(), this.Font());
        this.World.Inner.Items.Returns(this.Items);
        this.World.Inner.Skills.Returns(new SyncedSkillCatalog());
        this.World.Inner.Foods.Returns(new SyncedFoodCatalog());
        this.World.Inner.Races.Returns(new SyncedRaceCatalog());
        this.World.Inner.Progression.Returns(new SyncedProgressionConfig());
        this.Art = StandInArt();
        PlayerFiles files = PlayerFiles.InMemory();
        this.State.Marks.Bind(files.Heroes, new Guid("11111111-1111-1111-1111-111111111111"));
        arrange?.Invoke(this.World);
        this.Hud = new HudOverlayRenderer(session ?? this.World, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, files), this.Art, this.State, _ui, time: time);
        this.State.IsVisible = true;
        this.State.Windows.Open(this.Hud.PlayerWindow);
    }

    public SubstituteWorldSession World { get; } = new();

    public SyncedItemCatalog Items { get; } = new();

    public HudUiState State { get; } = new();

    public IVectorArtLibrary Art { get; }

    public HudOverlayRenderer Hud { get; }

    /// <summary>Draws the window until its fades are over, does <paramref name="before"/>, and returns the record of one more frame.</summary>
    public string Picture(HudPlayerTab tab, int width, int height, Vector2? mouse, Action? before = null)
    {
        _time += 10f;
        this.Draw(tab, width, height, mouse, _time);
        this.Draw(tab, width, height, mouse, _time + 0.1f);
        this.Draw(tab, width, height, mouse, _time + 1f);
        before?.Invoke();
        return FrameRecorder.Record(() => this.Draw(tab, width, height, mouse, _time + 1.1f));
    }

    /// <summary>Draws one frame of <paramref name="window"/>.</summary>
    public void Draw(HudWindow window, int width, int height, float? at = null)
    {
        HudWindowFrame frame = new(
            this.World, this.Art, _sprites, _geometry, _skin, _fontSet, Matrix4x4.Identity, Matrix4x4.Identity, width, height, null,
            AnimTime: at ?? _time, TransitionAlpha: 1f);
        window.Render(in frame);
    }

    /// <summary>A short name for a long list of answers.</summary>
    public static string Digest(StringBuilder answers) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(answers.ToString())), 0, 8);

    public static Vector2 Middle(in RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    public static string Text(in RectangleF rect) =>
        string.Create(CultureInfo.InvariantCulture, $"{rect.X},{rect.Y},{rect.Width},{rect.Height}");

    public void Dispose()
    {
        this.Hud.Dispose();
        _ui.Dispose();
        _fontSet.Dispose();
        foreach (IDisposable held in _fonts)
        {
            held.Dispose();
        }

        _skin.Dispose();
        _geometry.Dispose();
        _sprites.Dispose();
        _device.Dispose();
        ((IAsyncDisposable)this.World).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    private void Draw(HudPlayerTab tab, int width, int height, Vector2? mouse, float time)
    {
        HudWindowFrame frame = new(
            this.World, this.Art, _sprites, _geometry, _skin, _fontSet, Matrix4x4.Identity, Matrix4x4.Identity, width, height, mouse,
            AnimTime: time, TransitionAlpha: 1f);
        tab.Render(in frame);
    }

    // Each letter has its own place in the atlas, so two words never record alike.
    private BitmapFont Font()
    {
        Texture2D texture = new(_device.Gl, _device.StateCache, 1024, 16);
        BitmapFontAtlas atlas = new(texture);
        for (char c = ' '; c <= '~'; c++)
        {
            atlas.AddGlyph(new FontGlyph(c, new RectangleF((c - ' ') * 8f, 0f, 8f, 16f), 0f, 0f, 6f));
        }

        BitmapFont font = new("record", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
        _fonts.Add(font);
        _fonts.Add(texture);
        return font;
    }

    private static IVectorArtLibrary StandInArt()
    {
        IVectorArtLibrary art = Substitute.For<IVectorArtLibrary>();
        Dictionary<uint, CompiledItemVectorArt> items = [];
        _ = art.TryGetItem(Arg.Any<uint>(), out Arg.Any<CompiledItemVectorArt?>()).Returns(call =>
        {
            uint id = (uint)call[0];
            if (!items.TryGetValue(id, out CompiledItemVectorArt? item))
            {
                item = new CompiledItemVectorArt(Vector2.Zero, [Box(VectorBoneId.Body, ColorOf(id), 4f + (id % 7))])
                {
                    ItemId = id,
                    Key = "stand_in",
                    DisplayName = "Stand-in",
                    Tier = 1,
                    CategoryLabel = "stand_in",
                    AccentColor = ColorOf(id),
                    RestAngleRad = 0f,
                    WorldScale = 1f,
                };
                items[id] = item;
            }

            call[1] = item;
            return true;
        });
        BonePose[] pose = new BonePose[(int)VectorBoneId.Count];
        Array.Fill(pose, BonePose.Identity);
        CompiledVectorRig rig = new(
            34f, 34f, new Vector2[(int)VectorBoneId.Count], [Box(VectorBoneId.Body, ColorOf(3U), 8f)],
            new Dictionary<string, CompiledVectorAnimation>(StringComparer.OrdinalIgnoreCase)
            {
                ["idle"] = new CompiledVectorAnimation(1f, true, [new CompiledKeyframe(0f, pose), new CompiledKeyframe(1f, pose)]),
            })
        {
            Id = "stand_in",
            Title = "Stand-in",
            Level = 1,
            AccentColor = ColorOf(1U),
            HeadTopOffset = 30f,
            SouthGrip = Vector2.Zero,
            SideGrip = Vector2.Zero,
            NorthGrip = Vector2.Zero,
        };
        art.DefaultCharacterRig.Returns(rig);
        return art;
    }

    private static ColorRgba ColorOf(uint id) => new((byte)(40 + (id * 37 % 200)), (byte)(40 + (id * 91 % 200)), (byte)(40 + (id * 53 % 200)), 255);

    private static CompiledVectorShape Box(VectorBoneId bone, ColorRgba color, float half) =>
        new(VectorShapeKind.Rect, bone, VectorFacingFilter.Any, Vector2.Zero, new Vector2(half * 2f, half), 0f, 0f, color, false, default, 0f, null);

    /// <summary>Gets a window-pixel point and size as the windows take them: on the canvas of the UI scale.</summary>
    public (Vector2 Point, int Width, int Height) OnCanvas(Vector2 point, int width, int height)
    {
        _ui.Resize(width, height);
        return (_ui.ToCanvas(point), _ui.CanvasWidth, _ui.CanvasHeight);
    }
}
