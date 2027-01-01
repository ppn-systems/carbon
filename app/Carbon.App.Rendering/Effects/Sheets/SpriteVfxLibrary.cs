// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Configuration;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.App.Rendering.Effects.Sheets;

/// <summary>
/// The curated 15 FPS VFX sheets (ADR-048): what each clip is, from the manifest, and which of them are ready to draw.
/// No sheet is loaded with the world, which would hold large buffers. A sheet is read when it is first asked for, away from
/// the frame (<see cref="VfxSheetLoader"/>), and uploaded by a later <see cref="Upload"/>. Lookups allocate nothing.
/// </summary>
internal sealed class SpriteVfxLibrary : IDisposable
{
    /// <summary>The most sheets one <see cref="Upload"/> hands to the graphics device.</summary>
    internal const int UploadsPerFrame = 2;

    // The sheet of clip i at full size is slot i, halved for pixel art slot i + Halved.
    private const int Halved = 256;

    private readonly ResolvedVfxClip?[] _specs = new ResolvedVfxClip?[Halved];
    private readonly LoadedClip?[] _clips = new LoadedClip?[Halved * 2];
    private readonly bool[] _asked = new bool[Halved * 2];
    private readonly VfxSheetLoader _loader;
    private int _specCount;
    private bool _disposed;

    private SpriteVfxLibrary(IGraphicsDevice device) => _loader = new VfxSheetLoader(device);

    /// <summary>Gets whether any GPU VFX sheets loaded cleanly.</summary>
    public bool HasAny => _specCount > 0;

    /// <summary>Gets how many sheets are being read or wait for their upload.</summary>
    internal int LoadingCount => _loader.Pending;

    /// <summary>Indexes all merged base and overlay manifest clips for on-demand GPU <see cref="Texture2D"/> upload (ADR-069).</summary>
    public static SpriteVfxLibrary Load(IGraphicsDevice device, IReadOnlyList<string>? overlayDirectories = null) =>
        Load(device, ResourcePathLocator.Machine(), overlayDirectories);

    /// <summary>The same, with the shipped manifest searched for in <paramref name="resources"/>.</summary>
    public static SpriteVfxLibrary Load(IGraphicsDevice device, ResourceRoots resources, IReadOnlyList<string>? overlayDirectories = null)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(resources);
        SpriteVfxLibrary lib = new(device);
        if (device.Gl is null)
        {
            return lib;
        }

        VfxManifest? baseManifest = VfxManifest.LoadOrNull(resources, out string? baseDir);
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

    /// <summary>
    /// Asks for the sheet of a clip, which starts loading it the first time. With <paramref name="pixelArt"/> a large sheet
    /// comes halved (<see cref="VfxPixelSnap.Halvings"/>).
    /// </summary>
    /// <returns><see langword="false"/> for a clip without a sheet and for a sheet that could not be loaded.</returns>
    public bool Request(VfxClipId clipId, bool pixelArt, [NotNullWhen(true)] out ResolvedVfxClip? spec)
    {
        spec = _disposed ? null : _specs[(byte)clipId];
        if (spec is null)
        {
            return false;
        }

        int slot = Slot(spec, pixelArt);
        if (!_asked[slot])
        {
            // Asked once: a missing or corrupt sheet is not retried.
            _asked[slot] = true;
            _loader.Start(slot, spec, Halvings(spec, pixelArt));
        }

        return _clips[slot] is not null || _loader.IsLoading(slot);
    }

    /// <summary>Gets the clip if its sheet is ready; if it is not, asks for it (<see cref="Request"/>).</summary>
    public bool TryGet(VfxClipId clipId, bool pixelArt, [NotNullWhen(true)] out LoadedClip? clip)
    {
        clip = this.Request(clipId, pixelArt, out ResolvedVfxClip? spec) ? _clips[Slot(spec, pixelArt)] : null;
        return clip is not null;
    }

    /// <summary>Gets the clip at once, waiting for its sheet: for a caller that draws a single picture.</summary>
    public bool TryLoad(VfxClipId clipId, bool pixelArt, [NotNullWhen(true)] out LoadedClip? clip)
    {
        if (this.Request(clipId, pixelArt, out ResolvedVfxClip? spec))
        {
            int slot = Slot(spec, pixelArt);
            _loader.Wait(slot);
            _ = this.Finish(slot);
        }

        return this.TryGet(clipId, pixelArt, out clip);
    }

    /// <summary>Uploads sheets that have been read, at most <see cref="UploadsPerFrame"/>. Call it on the loop thread.</summary>
    public void Upload()
    {
        if (_loader.Pending == 0)
        {
            return;
        }

        int uploaded = 0;
        for (int slot = 0; slot < _clips.Length && uploaded < UploadsPerFrame; slot++)
        {
            if (this.Finish(slot))
            {
                uploaded++;
            }
        }
    }

    /// <summary>Waits for every requested sheet to finish reading and uploads it (tests).</summary>
    internal void WaitForAsked()
    {
        for (int slot = 0; slot < _clips.Length; slot++)
        {
            if (_loader.IsLoading(slot))
            {
                _loader.Wait(slot);
                _ = this.Finish(slot);
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _loader.Dispose();
        for (int i = 0; i < _clips.Length; i++)
        {
            _clips[i]?.Texture.Dispose();
            _clips[i] = null;
        }

        Array.Clear(_specs);
        _specCount = 0;
        _disposed = true;
    }

    private static int Halvings(ResolvedVfxClip spec, bool pixelArt) => pixelArt && spec.Frames.Length > 0
        ? VfxPixelSnap.Halvings((int)spec.Frames[0].Width, (int)spec.Frames[0].Height)
        : 0;

    // A small sheet is the same picture either way, so it has one slot.
    private static int Slot(ResolvedVfxClip spec, bool pixelArt) => Halvings(spec, pixelArt) > 0 ? spec.Id + Halved : spec.Id;

    // Takes what the loader has for a slot; true when that was a texture.
    private bool Finish(int slot)
    {
        if (!_loader.IsLoading(slot) || !_loader.TryFinish(slot, _specs[slot % Halved]!, out LoadedClip? clip))
        {
            return false;
        }

        _clips[slot] = clip;
        return clip is not null;
    }

    internal sealed class LoadedClip(Texture2D texture, RectangleF[] frames, float shrink, ResolvedVfxClip spec)
    {
        public Texture2D Texture { get; } = texture;
        public RectangleF[] Frames { get; } = frames;
        public Vector2 Origin { get; } = spec.Origin / shrink;
        public float Fps => spec.Fps;
        public float NaturalDuration => spec.NaturalDuration;
        public bool DefaultAdditive => spec.DefaultAdditive;
        public bool Upright => spec.Upright;
        public float DefaultScale => spec.DefaultScale;

        /// <summary>Gets how many pixels of the sheet's file one pixel of <see cref="Texture"/> stands for, along an edge.</summary>
        public float Shrink { get; } = shrink;
    }
}
