// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Graphics.OpenGL.Textures;

/// <summary>
/// Specifies the pixel storage format for GPU textures.
/// </summary>
public enum TextureFormat
{
    /// <summary>
    /// 32-bit color format with 8 bits per RGBA component.
    /// </summary>
    Rgba8 = 0,

    /// <summary>
    /// One byte of coverage per texel, read by a shader as white with that alpha (glyph atlases, ADR-146).
    /// </summary>
    Coverage8 = 1
}
