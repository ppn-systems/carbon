// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>A decoded UI panel split into its body mask and frame art (RGBA8, <paramref name="Width"/> × <paramref name="Height"/>).</summary>
internal sealed record PanelImage(int Width, int Height, byte[] Body, byte[] Frame, bool HasFile, bool HasSolidBody = false)
{
    /// <summary>Gets or sets the body's pixel rectangle inside the atlas (set by <see cref="PanelAtlasLayout.Pack"/>).</summary>
    public RectangleF BodySource { get; set; }

    /// <summary>Gets or sets the frame's pixel rectangle inside the atlas (set by <see cref="PanelAtlasLayout.Pack"/>).</summary>
    public RectangleF FrameSource { get; set; }
}
