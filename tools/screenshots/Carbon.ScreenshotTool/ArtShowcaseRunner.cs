// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Ui.Fonts;
using Carbon.App.VectorArt;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Configuration;
using Carbon.Graphics.Windowing.Silk.Window;
using Carbon.Items.Catalog;
using Carbon.Progression.Actors;
using Carbon.ScreenshotTool.Sheets;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Headless-friendly windowed visual showcase generator (<c>--showcase &lt;outputDir&gt;</c>)
/// that renders upgraded <c>.cvg.json</c> monster rigs, attack animations, VFX trails,
/// items, and structures to BMP files for automated visual inspection.
/// </summary>
internal static class ArtShowcaseRunner
{
    public static int Run(string outputDir, ResourceRoots resources, GraphicsProfile profile)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDir);
        _ = Directory.CreateDirectory(outputDir);

        WindowSettings settings = new()
        {
            Title = "Carbon Art Showcase Capture",
            Width = 1280,
            Height = 720,
            IsVSyncEnabled = false,
            IsResizable = false,
            Profile = profile,
        };

        using GameWindow window = new(settings);
        bool rendered = false;
        string? failure = "the window drew no frame";

        window.Render += (w, _) =>
        {
            if (!rendered)
            {
                rendered = true;
                failure = RenderAndCapture(w, outputDir, resources);
                w.Close();
            }
        };

        window.Run();
        if (failure is null)
        {
            return 0;
        }

        Console.Error.WriteLine($"showcase: {failure}");
        return 1;
    }

    /// <summary>Draws every sheet; returns why one could not be drawn, or <see langword="null"/> when all were.</summary>
    private static string? RenderAndCapture(IGameWindow window, string outputDir, ResourceRoots resources)
    {
        VectorArtLibrary? art = VectorArtLibrary.LoadOrDefault(resources);
        if (art is null)
        {
            return "no art: resources/art/catalog.cvg.json was not found above the tool or the working directory";
        }

        ItemRules itemRules = ItemRules.LoadShippedDefaults(); // offline capture tool: no server, so the shipped tables
        if (MissingArt(art, itemRules) is { } missing)
        {
            return $"the art has no {missing}, so some sheets cannot be drawn";
        }

        using GeometryBatch geom = new(window.Device);
        using SpriteBatch sprites = new(window.Device);
        (GameFontSet fonts, Texture2D whitePixel) = GameFontLoader.LoadSet(window.Device, resources);

        try
        {
            window.Device.SetViewport(0, 0, (uint)window.Width, (uint)window.Height);
            using SheetSurface surface = new(window, geom, sprites, fonts, art, itemRules, outputDir, resources);
            foreach (IShowcaseSheet sheet in SheetList.All)
            {
                sheet.Draw(surface);
            }
        }
        finally
        {
            fonts.Dispose();
            whitePixel.Dispose();
        }

        return null;
    }

    // The filmstrip and gear sheets skip themselves without these.
    private static string? MissingArt(VectorArtLibrary art, ItemRules rules) =>
        art.DefaultCharacterRig is null ? "character rig"
        : !art.TryGetMonster(WorldActorCatalog.WildSlime, out _) ? "wild slime rig"
        : !art.TryGetItem(rules.ItemCatalog.ResolveId("iron_sword"), out _) ? "iron_sword"
        : null;
}
