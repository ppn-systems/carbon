// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.Desktop.Ui.Skin.Panels;

/// <summary>
/// The one texture that holds every style's body and frame (audit round 2, PERF-8): HUD panels drawn one after another
/// share it, so the sprite batch does not break its batch per panel.
/// </summary>
internal sealed class PanelAtlas : IDisposable
{
    private readonly PanelSlice[] _slices;

    private PanelAtlas(Texture2D texture, PanelSlice[] slices)
    {
        this.Texture = texture;
        _slices = slices;
    }

    public Texture2D Texture { get; }

    /// <summary>Gets the number of styles held.</summary>
    public int Count => _slices.Length;

    public PanelSlice this[UiPanelStyle style] => _slices[(int)style];

    /// <summary>Packs the pictures, one per <see cref="UiPanelStyle"/> in its order, and uploads them onto <paramref name="device"/>.</summary>
    public static PanelAtlas Upload(IGraphicsDevice device, IReadOnlyList<PanelPicture> pictures)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(pictures);

        // A shared image is packed once.
        List<PanelImage> images = [];
        int[] at = new int[pictures.Count];
        for (int i = 0; i < pictures.Count; i++)
        {
            at[i] = images.IndexOf(pictures[i].Image);
            if (at[i] < 0)
            {
                at[i] = images.Count;
                images.Add(pictures[i].Image);
            }
        }

        PanelAtlasLayout layout = PanelAtlasLayout.Pack(images);
        PanelSlice[] slices = new PanelSlice[pictures.Count];
        for (int i = 0; i < pictures.Count; i++)
        {
            (RectangleF body, RectangleF frame) = layout.Places[at[i]];
            slices[i] = new PanelSlice(body, frame, pictures[i].Margins);
        }

        return new PanelAtlas(CreateTexture(device, layout), slices);
    }

    public void Dispose() => this.Texture.Dispose();

    private static Texture2D CreateTexture(IGraphicsDevice device, PanelAtlasLayout layout)
    {
        Texture2D? texture = null;
        try
        {
            texture = new Texture2D(
                device.Gl,
                device.StateCache,
                (uint)layout.Width,
                (uint)layout.Height,
                TextureFormat.Rgba8,
                TextureFilter.Nearest,
                TextureWrap.ClampToEdge);
            texture.SetData(layout.Pixels);
            Texture2D owned = texture;
            texture = null;
            return owned;
        }
        finally
        {
            texture?.Dispose();
        }
    }
}
