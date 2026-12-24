// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Graphics.Assets.Decoders;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// GPU texture and frame rectangle repository for curated 15 FPS Gigapack VFX spritesheets (ADR-048).
/// Indexes manifest metadata during initialization and decodes/uploads each sheet on first play so entering
/// the world allocates zero upfront LOH spritesheet buffers while keeping subsequent frame lookups allocation-free.
/// </summary>
internal sealed class SpriteVfxLibrary : IDisposable
{
    private readonly IGraphicsDevice _device;
    private readonly ResolvedVfxClip?[] _specs = new ResolvedVfxClip?[256];
    private readonly LoadedClip?[] _clips = new LoadedClip?[256];
    private readonly LoadedClip?[] _pixelClips = new LoadedClip?[256];
    private readonly bool[] _tried = new bool[512];
    private int _specCount;
    private bool _disposed;

    private SpriteVfxLibrary(IGraphicsDevice device) => _device = device;

    /// <summary>Gets whether any GPU VFX sheets loaded cleanly.</summary>
    public bool HasAny => _specCount > 0;

    /// <summary>Indexes all merged base and overlay manifest clips for on-demand GPU <see cref="Texture2D"/> upload (ADR-069).</summary>
    public static SpriteVfxLibrary Load(IGraphicsDevice device, IReadOnlyList<string>? overlayDirectories = null)
    {
        ArgumentNullException.ThrowIfNull(device);
        SpriteVfxLibrary lib = new(device);
        if (device.Gl is null)
        {
            return lib;
        }

        VfxManifest? baseManifest = VfxManifest.LoadOrNull(out string? baseDir);
        List<ResolvedVfxClip> clips = VfxManifestMerger.Merge(baseManifest, baseDir, overlayDirectories);
        for (int i = 0; i < clips.Count; i++)
        {
            ResolvedVfxClip spec = clips[i];
            if (lib._specs[spec.Id] is null)
            {
                lib._specCount++;
            }

            lib._specs[spec.Id] = spec;
        }

        return lib;
    }

    /// <summary>Gets the clip at the sheet's full size.</summary>
    public bool TryGet(VfxClipId clipId, out LoadedClip clip) => this.TryGet(clipId, pixelArt: false, out clip);

    /// <summary>
    /// Gets the clip, loading it on first use. With <paramref name="pixelArt"/> a large sheet comes halved
    /// (<see cref="VfxPixelSnap.Halvings"/>); <see cref="LoadedClip.Shrink"/> says by how much.
    /// </summary>
    public bool TryGet(VfxClipId clipId, bool pixelArt, out LoadedClip clip)
    {
        byte index = (byte)clipId;
        LoadedClip?[] cache = pixelArt ? _pixelClips : _clips;
        LoadedClip? found = _disposed ? null : cache[index];
        if (found is not null)
        {
            clip = found;
            return true;
        }

        ResolvedVfxClip? spec = _specs[index];
        int slot = pixelArt ? index + 256 : index;
        if (_disposed || spec is null || _tried[slot] || _device.Gl is null)
        {
            clip = null!;
            return false;
        }

        // Marked before loading so a missing or corrupt sheet is not retried every frame.
        _tried[slot] = true;

        int halvings = pixelArt && spec.Frames.Length > 0
            ? VfxPixelSnap.Halvings(clipId, (int)spec.Frames[0].Width, (int)spec.Frames[0].Height)
            : 0;
        if (pixelArt && halvings == 0)
        {
            // A small sheet is the same picture either way; both caches share its texture.
            if (!this.TryGet(clipId, pixelArt: false, out clip))
            {
                return false;
            }

            cache[index] = clip;
            return true;
        }

        DecodedImage decoded;
        using (FileStream stream = File.OpenRead(spec.SheetPath))
        {
            decoded = ImageDecoder.Decode(stream);
        }

        RectangleF[] frames = spec.Frames;
        if (halvings > 0)
        {
            (decoded, frames) = Halved(decoded, frames, halvings);
        }

        Texture2D tex = new(
            _device.Gl,
            _device.StateCache,
            (uint)decoded.Width,
            (uint)decoded.Height,
            TextureFormat.Rgba8,
            TextureFilter.Nearest,
            TextureWrap.ClampToEdge);
        tex.SetData(decoded.Pixels);

        float shrink = 1 << halvings;
        found = new LoadedClip(
            tex,
            frames,
            spec.Origin / shrink,
            spec.Fps,
            spec.NaturalDuration,
            spec.DefaultAdditive,
            spec.Upright,
            spec.DefaultScale,
            shrink);
        cache[index] = found;
        clip = found;
        return true;
    }

    /// <summary>Packs every frame, halved <paramref name="halvings"/> times, into a new near-square sheet.</summary>
    internal static (DecodedImage Sheet, RectangleF[] Frames) Halved(in DecodedImage sheet, RectangleF[] frames, int halvings)
    {
        int cellWidth = 0;
        int cellHeight = 0;
        for (int i = 0; i < frames.Length; i++)
        {
            cellWidth = Math.Max(cellWidth, Shrunk((int)frames[i].Width, halvings));
            cellHeight = Math.Max(cellHeight, Shrunk((int)frames[i].Height, halvings));
        }

        int columns = (int)MathF.Ceiling(MathF.Sqrt(frames.Length));
        int rows = (frames.Length + columns - 1) / columns;
        int width = columns * cellWidth;
        byte[] pixels = new byte[width * rows * cellHeight * 4];
        RectangleF[] packed = new RectangleF[frames.Length];

        for (int i = 0; i < frames.Length; i++)
        {
            int left = (int)frames[i].X;
            int top = (int)frames[i].Y;
            // A mod's sheet may be smaller than its frame grid: what lies outside it is empty.
            int frameWidth = Math.Clamp(sheet.Width - left, 0, (int)frames[i].Width);
            int frameHeight = frameWidth > 0 ? Math.Clamp(sheet.Height - top, 0, (int)frames[i].Height) : 0;

            byte[] picture = new byte[frameWidth * frameHeight * 4];
            for (int row = 0; row < frameHeight; row++)
            {
                sheet.Pixels.Slice((((top + row) * sheet.Width) + left) * 4, frameWidth * 4).CopyTo(picture.AsSpan(row * frameWidth * 4));
            }

            for (int step = 0; step < halvings; step++)
            {
                byte[] half = new byte[Shrunk(frameWidth, 1) * Shrunk(frameHeight, 1) * 4];
                VfxPixelSnap.Halve(picture, frameWidth, 0, 0, frameWidth, frameHeight, half, Shrunk(frameWidth, 1), 0, 0);
                (picture, frameWidth, frameHeight) = (half, Shrunk(frameWidth, 1), Shrunk(frameHeight, 1));
            }

            int x = i % columns * cellWidth;
            int y = i / columns * cellHeight;
            for (int row = 0; row < frameHeight; row++)
            {
                picture.AsSpan(row * frameWidth * 4, frameWidth * 4).CopyTo(pixels.AsSpan((((y + row) * width) + x) * 4));
            }

            packed[i] = new RectangleF(x, y, frameWidth, frameHeight);
        }

        return (new DecodedImage(width, rows * cellHeight, pixels), packed);
    }

    private static int Shrunk(int size, int halvings)
    {
        for (int step = 0; step < halvings; step++)
        {
            size = (size + 1) / 2;
        }

        return size;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        for (int i = 0; i < _clips.Length; i++)
        {
            if (_pixelClips[i] is { } pixel && !ReferenceEquals(pixel, _clips[i]))
            {
                pixel.Texture.Dispose();
            }

            _clips[i]?.Texture.Dispose();
            _clips[i] = null;
            _pixelClips[i] = null;
            _specs[i] = null;
        }

        _specCount = 0;
        _disposed = true;
    }

    internal sealed class LoadedClip
    {
        public LoadedClip(Texture2D texture, RectangleF[] frames, Vector2 origin, float fps, float naturalDuration, bool defaultAdditive, bool upright, float defaultScale, float shrink)
        {
            this.Texture = texture;
            this.Frames = frames;
            this.Origin = origin;
            this.Fps = fps;
            this.NaturalDuration = naturalDuration;
            this.DefaultAdditive = defaultAdditive;
            this.Upright = upright;
            this.DefaultScale = defaultScale;
            this.Shrink = shrink;
        }

        public Texture2D Texture { get; }
        public RectangleF[] Frames { get; }
        public Vector2 Origin { get; }
        public float Fps { get; }
        public float NaturalDuration { get; }
        public bool DefaultAdditive { get; }
        public bool Upright { get; }
        public float DefaultScale { get; }

        /// <summary>Gets how many pixels of the sheet's file one pixel of <see cref="Texture"/> stands for, along an edge.</summary>
        public float Shrink { get; }
    }
}
