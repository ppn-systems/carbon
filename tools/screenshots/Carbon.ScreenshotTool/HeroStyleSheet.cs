// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Silk.NET.OpenGL;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Progression.Races;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Hero style sheets (<c>--showcase</c>): <c>hero_styles.bmp</c> shows every hairstyle in three facings on both bodies and
/// every head piece, <c>hero_armour.bmp</c> the worn sets and the face states. The black rows show silhouettes alone, and
/// the last row of each page is drawn one screen pixel per art pixel, as the world draws it.
/// </summary>
internal static class HeroStyleSheet
{
    private const float Zoom = 3f;

    // World units of one art pixel at 900p (ADR-051: pixel scale 3 over camera zoom 1.95).
    private const float ArtPixel = 1.54f;

    // Item ids of the shipped catalogue (items.json): an offline capture has no config sync.
    private static readonly ushort[] s_heads = [13, 314, 17, 21, 187, 322, 186, 318];

    private static readonly (string Label, ushort Chest, ushort Legs, ushort Feet, ushort Head)[] s_sets =
    [
        ("leather", 14, 15, 16, 13),
        ("wildhide", 315, 316, 317, 314),
        ("iron", 18, 19, 20, 17),
        ("chitin", 319, 320, 321, 318),
        ("stormscale", 323, 324, 325, 322),
        ("crystal", 22, 312, 313, 21),
    ];

    private static readonly BlendState s_silhouette = new(
        BlendingFactor.Zero,
        BlendingFactor.OneMinusSrcAlpha,
        BlendingFactor.Zero,
        BlendingFactor.One);

    private static readonly Direction8[] s_facings = [Direction8.South, Direction8.East, Direction8.North];

    /// <summary>Renders both pages and captures them.</summary>
    public static void Render(
        IGameWindow window,
        GeometryBatch geom,
        SpriteBatch sprites,
        BitmapFont font,
        VectorArtLibrary art,
        Matrix4x4 ortho,
        string stylesPath,
        string armourPath)
    {
        // Offline capture tool: no server, so the build-time races.json (the server sends the same document).
        RaceCatalog races = RaceCatalog.LoadShippedDefaults();
        RaceDefinition race = races.Races[0];
        Matrix4x4 world = Matrix4x4.CreateScale(Zoom, Zoom, 1f) * ortho;
        Matrix4x4 small = Matrix4x4.CreateScale(1f / ArtPixel, 1f / ArtPixel, 1f) * ortho;
        geom.MinLineThickness = ArtPixel;

        Clear(window);
        geom.Begin(world);
        for (int body = 0; body < race.Bodies.Count && body < 2; body++)
        {
            for (int style = 0; style < 4; style++)
            {
                for (int f = 0; f < s_facings.Length; f++)
                {
                    Vector2 foot = Cell(geom, (style * 3) + f, 12, 40f + (body * 130f), 128f);
                    Draw(geom, art, races, Look(race, body, style, body == 0 ? 0 : 1), foot, s_facings[f], default);
                }
            }
        }

        for (int i = 0; i < s_heads.Length; i++)
        {
            VisualEquipmentLoadout head = new(HeadId: s_heads[i]);
            Draw(geom, art, races, Look(race, 0, 0, 1), Cell(geom, i, 8, 300f, 120f), Direction8.South, head);
            Draw(geom, art, races, Look(race, 0, 0, 1), Cell(geom, i, 8, 420f, 120f), Direction8.East, head);
        }

        geom.End();

        geom.Begin(world);
        for (int i = 0; i < s_heads.Length; i++)
        {
            _ = Cell(geom, i, 8, 540f, 115f, light: true);
        }

        geom.End();
        geom.Begin(world, s_silhouette);
        for (int i = 0; i < s_heads.Length; i++)
        {
            Draw(geom, art, races, Look(race, 0, 0, 1), Foot(i, 8, 540f, 115f), Direction8.South, new(HeadId: s_heads[i]));
        }

        geom.End();

        geom.Begin(small);
        for (int body = 0; body < 2; body++)
        {
            for (int i = 0; i < 12; i++)
            {
                Vector2 pixel = new(30f + (i * 34f) + (body * 440f), 700f);
                Draw(geom, art, races, Look(race, body, i / 3, body == 0 ? 0 : 1), pixel * ArtPixel, s_facings[i % 3], default);
            }
        }

        for (int i = 0; i < s_heads.Length; i++)
        {
            Vector2 pixel = new(920f + (i * 44f), 700f);
            Draw(geom, art, races, Look(race, 0, 0, 1), pixel * ArtPixel, Direction8.South, new(HeadId: s_heads[i]));
        }

        geom.End();
        Title(sprites, font, ortho, "HAIR (4 STYLES x S/E/N x 2 BODIES), HEAD PIECES, SILHOUETTES, ART-PIXEL SIZE");
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, stylesPath);

        Clear(window);
        geom.Begin(world);
        for (int i = 0; i < s_sets.Length; i++)
        {
            VisualEquipmentLoadout set = Set(i);
            for (int f = 0; f < s_facings.Length; f++)
            {
                Draw(geom, art, races, Look(race, i & 1, i % 4, 2), Cell(geom, (i * 3) + f, 18, 40f, 130f), s_facings[f], set);
            }
        }

        // Face states: idle, blink times, hurt, downed, sleep, eat.
        (string Clip, float Time, float Hurt, Direction8 Dir)[] faces =
        [
            ("idle", 0f, 0f, Direction8.South),
            ("idle", 0f, 1f, Direction8.South),
            ("idle", 0f, 1f, Direction8.East),
            ("downed", 1f, 0f, Direction8.South),
            ("sleep", 0.4f, 0f, Direction8.South),
            ("eat", 0.1f, 0f, Direction8.South),
            ("eat", 0.4f, 0f, Direction8.South),
            ("eat", 0.1f, 0f, Direction8.East),
        ];
        for (int i = 0; i < faces.Length; i++)
        {
            Vector2 foot = Cell(geom, i, 8, 300f, 130f);
            Draw(geom, art, races, Look(race, 1, 3, 1), foot, faces[i].Dir, default, faces[i].Clip, faces[i].Time, faces[i].Hurt);
        }

        geom.End();
        geom.Begin(world);
        for (int i = 0; i < s_sets.Length * 2; i++)
        {
            _ = Cell(geom, i, 12, 440f, 130f, light: true);
        }

        geom.End();
        geom.Begin(world, s_silhouette);
        for (int i = 0; i < s_sets.Length * 2; i++)
        {
            Draw(geom, art, races, Look(race, 0, 0, 1), Foot(i, 12, 440f, 130f), i % 2 == 0 ? Direction8.South : Direction8.East, Set(i / 2));
        }

        geom.End();

        geom.Begin(small);
        for (int i = 0; i < s_sets.Length * 3; i++)
        {
            Vector2 pixel = new(40f + (i * 68f), 660f);
            Draw(geom, art, races, Look(race, 0, 0, 2), pixel * ArtPixel, s_facings[i % 3], Set(i / 3));
        }

        geom.End();
        geom.MinLineThickness = 0f;
        Title(sprites, font, ortho, "ARMOUR SETS (S/E/N), FACE STATES, SILHOUETTES, ART-PIXEL SIZE");
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, armourPath);
    }

    private static VisualEquipmentLoadout Set(int i) => new(s_sets[i].Head, s_sets[i].Chest, s_sets[i].Legs, s_sets[i].Feet);

    private static void Clear(IGameWindow window)
    {
        window.Device.SetClearColor(new Vector4(0.07f, 0.09f, 0.12f, 1.0f));
        window.Device.Clear(ClearBufferMask.ColorBufferBit);
    }

    private static void Title(SpriteBatch sprites, BitmapFont font, Matrix4x4 ortho, string title)
    {
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        sprites.DrawOutlinedString(font, title, new Vector2(16f, 10f), new ColorRgba(250, 204, 21, 255), new ColorRgba(0, 0, 0, 255), 1, 1.0f);
        sprites.End();
    }

    // Screen pixels to world units of the zoomed batch.
    private static Vector2 Foot(int column, int columns, float top, float height)
    {
        float width = 1280f / columns;
        return new Vector2((column + 0.5f) * width, top + (height * 0.9f)) / Zoom;
    }

    private static Vector2 Cell(GeometryBatch geom, int column, int columns, float top, float height, bool light = false)
    {
        float width = 1280f / columns;
        ColorRgba back = light ? new ColorRgba(203, 213, 225, 255) : new ColorRgba(74, 96, 72, 255);
        geom.FillRectangle(new RectangleF(((column * width) + 2f) / Zoom, (top + 2f) / Zoom, (width - 4f) / Zoom, (height - 4f) / Zoom), back);
        return Foot(column, columns, top, height);
    }

    private static CharacterLook Look(RaceDefinition race, int body, int hairStyle, int hairColor) =>
        new(race.Id, race.Bodies[body].Id, [(byte)hairStyle, (byte)hairColor, 0, 0]);

    private static void Draw(
        GeometryBatch geom,
        VectorArtLibrary art,
        RaceCatalog races,
        CharacterLook look,
        Vector2 foot,
        Direction8 dir,
        VisualEquipmentLoadout equipment,
        string clip = "idle",
        float time = 0f,
        float hurt = 0f)
    {
        if (!CharacterLookResolver.TryResolve(art, races, look, out CompiledVectorRig? rig, out CharacterPalette palette) || rig is null)
        {
            return;
        }

        VectorRigRenderer.DrawEntityRig(
            geom,
            rig,
            foot,
            dir,
            clip,
            time,
            isNormalized: clip == "downed",
            palette: palette,
            equipment: equipment,
            art: art,
            overlayTime: time,
            layers: new RigPoseLayers { HurtWeight = hurt, HitRemaining = hurt > 0f ? 0.1f : 0f });
    }
}
