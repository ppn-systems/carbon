// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.App.Abstractions.Configuration;
using Carbon.Graphics.Assets.Decoders;
using Carbon.Graphics.Ui.NineSlice;

namespace Carbon.App.Ui.Skin.Panels;

/// <summary>
/// Gets the picture of every <see cref="UiPanelStyle"/> from <c>resources/ui/panels</c>, with a plain bevel frame made up
/// for a missing file.
/// </summary>
internal static class PanelPictureSource
{
    private const int MadeUpSize = 32;

    /// <summary>Searches standard runtime directories for <c>resources/ui/panels</c>.</summary>
    public static string? TryFindPanelDirectory() => TryFindPanelDirectory(ResourcePathLocator.Machine());

    /// <summary>Searches <paramref name="resources"/> for <c>resources/ui/panels</c>.</summary>
    public static string? TryFindPanelDirectory(ResourceRoots resources) => resources.TryFindDirectory("bevel_panel.png", "ui", "panels");

    /// <summary>Gets the pictures in the order of <see cref="UiPanelStyle"/>.</summary>
    public static PanelPicture[] Load() => Load(ResourcePathLocator.Machine());

    /// <summary>The same, with the pictures searched for in <paramref name="resources"/>.</summary>
    public static PanelPicture[] Load(ResourceRoots resources)
    {
        string? directory = TryFindPanelDirectory(resources);
        Dictionary<string, (PanelImage Image, bool FromFile)> files = new(StringComparer.Ordinal);
        return
        [
            Picture("ornate_window.png", 10f),
            Picture("bevel_panel.png", 5f),
            Picture("bevel_panel.png", 4f),
            Picture("bevel_panel.png", 4f),
            Picture("bevel_panel.png", 4f),
            Picture("ornate_highlight.png", 10f),
        ];

        // Each file is decoded once, however many styles use it. A made-up picture has its own corners.
        PanelPicture Picture(string fileName, float margin)
        {
            if (!files.TryGetValue(fileName, out (PanelImage Image, bool FromFile) file))
            {
                string? path = directory is null ? null : Path.Combine(directory, fileName);
                file = path is not null && File.Exists(path)
                    ? (PanelCutter.Cut(ImageDecoder.Decode(File.ReadAllBytes(path))), true)
                    : (MakeUp(), false);
                files.Add(fileName, file);
            }

            return new PanelPicture(file.Image, new NineSliceMargins(file.FromFile ? margin : 4f));
        }
    }

    // A white border two pixels wide around a white body.
    private static PanelImage MakeUp()
    {
        byte[] body = new byte[MadeUpSize * MadeUpSize * 4];
        byte[] frame = new byte[MadeUpSize * MadeUpSize * 4];
        for (int y = 0; y < MadeUpSize; y++)
        {
            for (int x = 0; x < MadeUpSize; x++)
            {
                bool border = x <= 1 || x >= MadeUpSize - 2 || y <= 1 || y >= MadeUpSize - 2;
                (border ? frame : body).AsSpan(((y * MadeUpSize) + x) * 4, 4).Fill(255);
            }
        }

        return new PanelImage(MadeUpSize, MadeUpSize, body, frame);
    }
}
