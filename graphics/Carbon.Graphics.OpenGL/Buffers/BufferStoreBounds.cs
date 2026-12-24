// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.OpenGL.Buffers;

/// <summary>The limit a partial upload has inside the store the last full replace allocated.</summary>
internal static class BufferStoreBounds
{
    /// <summary>Throws when an upload ending at <paramref name="endBytes"/> reaches past <paramref name="storeBytes"/>.</summary>
    internal static void EnsureHolds(nuint storeBytes, nuint endBytes)
    {
        if (endBytes > storeBytes)
        {
            throw new InvalidOperationException("A partial upload reaches past the data of the last ReplaceData; replace the whole buffer or upload with discardBuffer.");
        }
    }
}
