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
    private bool _disposed;

    private SpriteVfxLibrary()
    {
    }

    /// <summary>Gets whether any GPU VFX sheets loaded cleanly.</summary>
    public bool HasAny => _loadedCount > 0;
    private int _loadedCount;

    /// <summary>Loads all manifest clips into GPU <see cref="Texture2D"/> textures with <see cref="TextureFilter.Nearest"/> and optional mod overlays (ADR-069).</summary>
    public static SpriteVfxLibrary Load(IGraphicsDevice device, IReadOnlyList<string>? overlayDirectories = null)
    {
        ArgumentNullException.ThrowIfNull(device);
        SpriteVfxLibrary lib = new();
        if (device.Gl is null)
        {
            return lib;
        }

        VfxManifest? manifest = VfxManifest.LoadOrNull(out string? dir);
        if (manifest is not null && dir is not null)
        {
            lib.LoadManifestClips(device, manifest, dir, overlayDirectories);
        }

        if (overlayDirectories is not null)
        {
            for (int i = 0; i < overlayDirectories.Count; i++)
            {
                string overlayManifestPath = Path.Combine(overlayDirectories[i], "vfx.json");
                if (!File.Exists(overlayManifestPath))
                {
                    continue;
                }

                VfxManifest? overlayManifest = System.Text.Json.JsonSerializer.Deserialize(
                    File.ReadAllBytes(overlayManifestPath),
                    VfxJsonContext.Default.VfxManifest);
                if (overlayManifest is not null)
                {
                    lib.LoadManifestClips(device, overlayManifest, overlayDirectories[i], overlayDirectories: null);
                }
            }
        }

        return lib;
    }

    private void LoadManifestClips(IGraphicsDevice device, VfxManifest manifest, string baseDir, IReadOnlyList<string>? overlayDirectories)
    {
        if (device.Gl is not { } gl)
        {
            return;
        }

        for (int i = 0; i < manifest.Clips.Count; i++)
        {
            VfxClipEntry entry = manifest.Clips[i];
            if (entry.Id == 0 || entry.FrameCount <= 0 || entry.FrameWidth <= 0 || entry.FrameHeight <= 0 || entry.Columns <= 0)
            {
                continue;
            }

            string relSheet = entry.Sheet.Replace('/', Path.DirectorySeparatorChar);
            string? fullPath = null;
            if (overlayDirectories is not null)
            {
                for (int o = overlayDirectories.Count - 1; o >= 0; o--)
                {
                    string candidate = Path.Combine(overlayDirectories[o], relSheet);
                    if (File.Exists(candidate))
                    {
                        fullPath = candidate;
                        break;
                    }
                }
            }

            fullPath ??= Path.Combine(baseDir, relSheet);
            if (!File.Exists(fullPath))
            {
                continue;
            }

            DecodedImage decoded = ImageDecoder.Decode(File.ReadAllBytes(fullPath));
            Texture2D tex = new(
                gl,
                device.StateCache,
                (uint)decoded.Width,
                (uint)decoded.Height,
                TextureFormat.Rgba8,
                TextureFilter.Nearest,
                TextureWrap.ClampToEdge);
            tex.SetData(decoded.Pixels);

            RectangleF[] frames = new RectangleF[entry.FrameCount];
            for (int f = 0; f < entry.FrameCount; f++)
            {
                int col = f % entry.Columns;
                int row = f / entry.Columns;
                frames[f] = new RectangleF(col * entry.FrameWidth, row * entry.FrameHeight, entry.FrameWidth, entry.FrameHeight);
            }

            float anchorY = entry.AnchorY > 0f ? Math.Clamp(entry.AnchorY, 0.05f, 1.0f) : 0.5f;
            float defaultScale = entry.DefaultScale > 0f ? entry.DefaultScale : 1.0f;
            Vector2 origin = new(entry.FrameWidth * 0.5f, entry.FrameHeight * anchorY);
            float fps = Math.Max(1, entry.Fps);
            if (_clips[entry.Id] is { } previous)
            {
                previous.Texture.Dispose();
            }
            else
            {
                _loadedCount++;
            }

            _clips[entry.Id] = new LoadedClip(tex, frames, origin, fps, entry.FrameCount / fps, entry.Additive, entry.Upright, defaultScale);
        }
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
