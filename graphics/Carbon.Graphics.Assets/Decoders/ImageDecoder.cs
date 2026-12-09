// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.IO;
using StbImageSharp;

namespace Carbon.Graphics.Assets.Decoders;

/// <summary>
/// Universal image decoder supporting PNG, JPEG, BMP, TGA, and QOI formats.
/// Zero native DLL dependencies; 100% Native AOT and trimming compliant.
/// </summary>
public static class ImageDecoder
{
    private const int QoiHeaderProbeBytes = 14;

    /// <summary>
    /// Decodes an image from raw memory bytes into an uncompressed 32-bit RGBA pixel buffer.
    /// </summary>
    /// <param name="data">The encoded file byte span.</param>
    /// <returns>A populated <see cref="DecodedImage"/> containing 32-bit RGBA pixel memory.</returns>
    public static DecodedImage Decode(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
        {
            throw new ArgumentException("Image byte data cannot be empty.", nameof(data));
        }

        // 1. Fast-path QOI check
        if (QoiDecoder.IsQoi(data))
        {
            return QoiDecoder.Decode(data);
        }

        // 2. Decode standard PNG / JPEG / BMP / TGA via StbImageSharp using a pooled buffer instead of data.ToArray()
        byte[] rented = ArrayPool<byte>.Shared.Rent(data.Length);
        try
        {
            data.CopyTo(rented);
            using MemoryStream ms = new(rented, 0, data.Length, writable: false);
            ImageResult result = ImageResult.FromStream(ms, ColorComponents.RedGreenBlueAlpha);
            return new DecodedImage(result.Width, result.Height, result.Data);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    /// <summary>
    /// Reads and decodes an image from a stream.
    /// </summary>
    /// <param name="stream">The source readable stream.</param>
    /// <returns>A populated <see cref="DecodedImage"/>.</returns>
    public static DecodedImage Decode(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream, nameof(stream));
        if (!stream.CanRead)
        {
            throw new ArgumentException("Stream must be readable.", nameof(stream));
        }

        if (stream.CanSeek)
        {
            long startPos = stream.Position;
            long remaining = stream.Length - startPos;
            if (remaining <= 0)
            {
                throw new ArgumentException("Image byte data cannot be empty.", nameof(stream));
            }

            Span<byte> header = stackalloc byte[QoiHeaderProbeBytes];
            int headerRead = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
            stream.Position = startPos;

            if (QoiDecoder.IsQoi(header[..headerRead]))
            {
                int qoiLength = checked((int)remaining);
                byte[] qoiBuffer = ArrayPool<byte>.Shared.Rent(qoiLength);
                try
                {
                    stream.ReadExactly(qoiBuffer, 0, qoiLength);
                    return QoiDecoder.Decode(qoiBuffer.AsSpan(0, qoiLength));
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(qoiBuffer);
                }
            }

            ImageResult seekableResult = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
            return new DecodedImage(seekableResult.Width, seekableResult.Height, seekableResult.Data);
        }

        using MemoryStream ms = new();
        stream.CopyTo(ms);
        if (ms.Length == 0)
        {
            throw new ArgumentException("Image byte data cannot be empty.", nameof(stream));
        }

        ms.Position = 0;
        if (ms.TryGetBuffer(out ArraySegment<byte> segment) && QoiDecoder.IsQoi(segment.AsSpan()))
        {
            return QoiDecoder.Decode(segment.AsSpan());
        }

        ImageResult result = ImageResult.FromStream(ms, ColorComponents.RedGreenBlueAlpha);
        return new DecodedImage(result.Width, result.Height, result.Data);
    }
}
