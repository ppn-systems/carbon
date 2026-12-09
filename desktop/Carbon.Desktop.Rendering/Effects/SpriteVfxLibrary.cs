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
/// Preloaded GPU texture and frame rectangle repository for curated 15 FPS Gigapack VFX spritesheets (ADR-048).
/// Allocates once at GPU initialization and serves zero-allocation frame lookups on hot render paths.
/// </summary>
internal sealed class SpriteVfxLibrary : IDisposable
{
    private readonly LoadedClip?[] _clips = new LoadedClip?[256];
    private int _loadedCount;
    private bool _disposed;

    private SpriteVfxLibrary()
    {
    }

    /// <summary>Gets whether any GPU VFX sheets loaded cleanly.</summary>
    public bool HasAny => _loadedCount > 0;

    /// <summary>Loads all merged base and overlay manifest clips into GPU <see cref="Texture2D"/> textures (ADR-069).</summary>
    public static SpriteVfxLibrary Load(IGraphicsDevice device, IReadOnlyList<string>? overlayDirectories = null)
    {
        ArgumentNullException.ThrowIfNull(device);
        SpriteVfxLibrary lib = new();
        if (device.Gl is not { } gl)
        {
            return lib;
        }

        VfxManifest? baseManifest = VfxManifest.LoadOrNull(out string? baseDir);
        List<ResolvedVfxClip> clips = VfxManifestMerger.Merge(baseManifest, baseDir, overlayDirectories);
        for (int i = 0; i < clips.Count; i++)
        {
            ResolvedVfxClip spec = clips[i];
            DecodedImage decoded = ImageDecoder.Decode(File.ReadAllBytes(spec.SheetPath));
            Texture2D tex = new(
                gl,
                device.StateCache,
                (uint)decoded.Width,
                (uint)decoded.Height,
                TextureFormat.Rgba8,
                TextureFilter.Nearest,
                TextureWrap.ClampToEdge);
            tex.SetData(decoded.Pixels);

            if (lib._clips[spec.Id] is null)
            {
                lib._loadedCount++;
            }
            else
            {
                lib._clips[spec.Id]!.Texture.Dispose();
            }

            lib._clips[spec.Id] = new LoadedClip(
                tex,
                spec.Frames,
                spec.Origin,
                spec.Fps,
                spec.NaturalDuration,
                spec.DefaultAdditive,
                spec.Upright,
                spec.DefaultScale);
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

        LoadedClip? found = _clips[(byte)clipId];
        if (found is null)
        {
            clip = null!;
            return false;
        }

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
        }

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
