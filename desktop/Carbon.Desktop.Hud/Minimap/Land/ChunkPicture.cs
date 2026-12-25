// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>Turns a chunk's baked ground into the picture both maps upload. Pure: the same ground gives the same picture.</summary>
internal static class ChunkPicture
{
    /// <summary>Bytes of one picture.</summary>
    public const int PixelByteCount = Chunk2D.Size * Chunk2D.Size * 4;

    public static void Compose(in ChunkGround ground, Span<byte> picture) => ground.Pixels.CopyTo(picture);
}
