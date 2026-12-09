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

    public bool TryGet(VfxClipId clipId, out LoadedClip clip)
    {
        if (_disposed)
        {
            clip = null!;
            return false;
        }

        byte index = (byte)clipId;
        LoadedClip? found = _clips[index];
        if (found is not null)
        {
            clip = found;
            return true;
        }

        ResolvedVfxClip? spec = _specs[index];
        if (spec is null || _device.Gl is not { } gl)
        {
            clip = null!;
            return false;
        }

        // Clear the pending spec regardless of outcome so a missing/corrupt sheet is not retried every frame.
        _specs[index] = null;

        DecodedImage decoded;
        using (FileStream stream = File.OpenRead(spec.SheetPath))
        {
            decoded = ImageDecoder.Decode(stream);
        }

        Texture2D tex = new(
            gl,
            _device.StateCache,
            (uint)decoded.Width,
            (uint)decoded.Height,
            TextureFormat.Rgba8,
            TextureFilter.Nearest,
            TextureWrap.ClampToEdge);
        tex.SetData(decoded.Pixels);

        found = new LoadedClip(
            tex,
            spec.Frames,
            spec.Origin,
            spec.Fps,
            spec.NaturalDuration,
            spec.DefaultAdditive,
            spec.Upright,
            spec.DefaultScale);
        _clips[index] = found;
        clip = found;
        return true;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        for (int i = 0; i < _clips.Length; i++)
        {
            _clips[i]?.Texture.Dispose();
            _clips[i] = null;
            _specs[i] = null;
        }

        _specCount = 0;
        _disposed = true;
    }

    internal sealed class LoadedClip
    {
        public LoadedClip(Texture2D texture, RectangleF[] frames, Vector2 origin, float fps, float naturalDuration, bool defaultAdditive, bool upright, float defaultScale)
        {
            this.Texture = texture;
            this.Frames = frames;
            this.Origin = origin;
            this.Fps = fps;
            this.NaturalDuration = naturalDuration;
            this.DefaultAdditive = defaultAdditive;
            this.Upright = upright;
            this.DefaultScale = defaultScale;
        }

        public Texture2D Texture { get; }
        public RectangleF[] Frames { get; }
        public Vector2 Origin { get; }
        public float Fps { get; }
        public float NaturalDuration { get; }
        public bool DefaultAdditive { get; }
        public bool Upright { get; }
        public float DefaultScale { get; }
    }
}
