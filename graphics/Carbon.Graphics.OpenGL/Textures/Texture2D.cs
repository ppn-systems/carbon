// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.States;
using Silk.NET.OpenGL;

namespace Carbon.Graphics.OpenGL.Textures;

/// <summary>
/// Encapsulates an OpenGL 2D texture resource with configurable filtering and coordinate wrapping.
/// </summary>
public sealed class Texture2D : ITexture
{
    private readonly GL _gl;
    private readonly GlStateCache _stateCache;
    private bool _disposed;

    /// <inheritdoc/>
    public uint Handle { get; }

    /// <inheritdoc/>
    public uint Width { get; }

    /// <inheritdoc/>
    public uint Height { get; }

    /// <summary>
    /// Gets the texture sampling filter.
    /// </summary>
    public TextureFilter Filter { get; }

    /// <summary>
    /// Gets the texture coordinate wrapping mode.
    /// </summary>
    public TextureWrap Wrap { get; }

    /// <summary>
    /// Gets the pixel format of this texture.
    /// </summary>
    public TextureFormat Format { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="Texture2D"/> class and allocates GPU storage.
    /// </summary>
    /// <param name="gl">The OpenGL API instance.</param>
    /// <param name="stateCache">The state cache manager.</param>
    /// <param name="width">The width of the texture in pixels.</param>
    /// <param name="height">The height of the texture in pixels.</param>
    /// <param name="format">The pixel color format.</param>
    /// <param name="filter">The sampling filter mode.</param>
    /// <param name="wrap">The coordinate wrap mode.</param>
    public unsafe Texture2D(
        GL gl,
        GlStateCache stateCache,
        uint width,
        uint height,
        TextureFormat format = TextureFormat.Rgba8,
        TextureFilter filter = TextureFilter.Nearest,
        TextureWrap wrap = TextureWrap.ClampToEdge)
    {
        _gl = gl ?? throw new ArgumentNullException(nameof(gl));
        _stateCache = stateCache ?? throw new ArgumentNullException(nameof(stateCache));
        ArgumentOutOfRangeException.ThrowIfZero(width, nameof(width));
        ArgumentOutOfRangeException.ThrowIfZero(height, nameof(height));

        this.Width = width;
        this.Height = height;
        this.Format = format;
        this.Filter = filter;
        this.Wrap = wrap;

        this.Handle = _gl.GenTexture();
        _stateCache.BindTexture(0, this.Handle);

        this.ApplySamplerParameters(filter, wrap);

        (InternalFormat internalFormat, PixelFormat pixelFormat, PixelType pixelType) = ResolveFormats(format);
        _gl.TexImage2D(TextureTarget.Texture2D, 0, internalFormat, width, height, 0, pixelFormat, pixelType, null);
        if (format == TextureFormat.Coverage8)
        {
            this.ReadAsWhiteAlpha();
        }
    }

    /// <inheritdoc/>
    public void Bind(int unit = 0)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _stateCache.BindTexture(unit, this.Handle);
    }

    /// <summary>
    /// Updates pixel data for this texture from a contiguous memory span.
    /// </summary>
    /// <param name="pixels">The span of raw pixel data.</param>
    /// <param name="x">The left pixel offset.</param>
    /// <param name="y">The top pixel offset.</param>
    /// <param name="width">The width of the updated region, or 0 to update full width.</param>
    /// <param name="height">The height of the updated region, or 0 to update full height.</param>
    public unsafe void SetData(ReadOnlySpan<byte> pixels, int x = 0, int y = 0, uint width = 0, uint height = 0)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfNegative(x, nameof(x));
        ArgumentOutOfRangeException.ThrowIfNegative(y, nameof(y));

        uint targetWidth = width == 0 ? this.Width : width;
        uint targetHeight = height == 0 ? this.Height : height;

        if ((ulong)(uint)x + targetWidth > this.Width)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Target region exceeds texture width.");
        }

        if ((ulong)(uint)y + targetHeight > this.Height)
        {
            throw new ArgumentOutOfRangeException(nameof(height), "Target region exceeds texture height.");
        }

        int bytesPerPixel = ResolveBytesPerPixel(this.Format);
        ulong requiredBytes = (ulong)targetWidth * targetHeight * (uint)bytesPerPixel;
        if ((ulong)pixels.Length < requiredBytes)
        {
            throw new ArgumentException("Pixel span is smaller than the target texture region.", nameof(pixels));
        }

        this.Bind(0);

        // Ensure 1-byte row unpack alignment for non-4-byte-aligned row strides to prevent skew
        bool needsUnalignedPack = (ulong)targetWidth * (uint)bytesPerPixel % 4 != 0;
        if (needsUnalignedPack)
        {
            _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        }

        (_, PixelFormat pixelFormat, PixelType pixelType) = ResolveFormats(this.Format);

        fixed (byte* ptr = pixels)
        {
            _gl.TexSubImage2D(TextureTarget.Texture2D, 0, x, y, targetWidth, targetHeight, pixelFormat, pixelType, ptr);
        }

        // Restore default 4-byte unpack alignment
        if (needsUnalignedPack)
        {
            _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 4);
        }
    }

    private void ApplySamplerParameters(TextureFilter filter, TextureWrap wrap)
    {
        int glFilter = filter == TextureFilter.Nearest ? (int)GLEnum.Nearest : (int)GLEnum.Linear;
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, glFilter);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, glFilter);

        int glWrap = wrap switch
        {
            TextureWrap.ClampToEdge => (int)GLEnum.ClampToEdge,
            TextureWrap.Repeat => (int)GLEnum.Repeat,
            TextureWrap.MirroredRepeat => (int)GLEnum.MirroredRepeat,
            _ => (int)GLEnum.ClampToEdge
        };

        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, glWrap);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, glWrap);
    }

    // The one stored channel is the alpha of a white texel, so no shader knows the difference.
    private void ReadAsWhiteAlpha()
    {
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureSwizzleR, (int)GLEnum.One);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureSwizzleG, (int)GLEnum.One);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureSwizzleB, (int)GLEnum.One);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureSwizzleA, (int)GLEnum.Red);
    }

    private static int ResolveBytesPerPixel(TextureFormat format) => format == TextureFormat.Coverage8 ? 1 : 4;

    private static (InternalFormat InternalFormat, PixelFormat PixelFormat, PixelType PixelType) ResolveFormats(TextureFormat format)
    {
        return format == TextureFormat.Coverage8
            ? (InternalFormat.R8, PixelFormat.Red, PixelType.UnsignedByte)
            : (InternalFormat.Rgba8, PixelFormat.Rgba, PixelType.UnsignedByte);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            _stateCache.InvalidateTexture(this.Handle);
            _gl.DeleteTexture(this.Handle);
            _disposed = true;
            GC.SuppressFinalize(this);
        }
    }
}
