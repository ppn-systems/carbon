// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Configuration;
using System;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.App.Scenes.Frame;

/// <summary>What a menu screen draws with besides the shared sprite batch: its shapes and its nine-slice skin.</summary>
internal sealed class MenuSurfaces : IDisposable
{
    /// <summary>Gets the batch of shapes, once loaded.</summary>
    public GeometryBatch? Geometry { get; private set; }

    /// <summary>Gets the nine-slice skin, once loaded.</summary>
    public NineSliceUiSkin? Skin { get; private set; }

    /// <summary>Creates both on <paramref name="device"/>.</summary>
    public void Load(IGraphicsDevice device, ResourceRoots resources)
    {
        this.Geometry = new GeometryBatch(device);
        this.Skin = NineSliceUiSkin.Load(device, resources);
    }

    /// <summary>Keeps the skin's edges sharp at <paramref name="scale"/> screen pixels per canvas unit.</summary>
    public void Sharpen(float scale)
    {
        if (this.Skin is { } skin)
        {
            skin.PixelScale = scale;
        }
    }

    public void Dispose()
    {
        this.Skin?.Dispose();
        this.Skin = null;
        this.Geometry?.Dispose();
        this.Geometry = null;
    }
}
