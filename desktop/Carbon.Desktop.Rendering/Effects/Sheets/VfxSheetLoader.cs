// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Graphics.Assets.Decoders;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.Desktop.Rendering.Effects.Sheets;

/// <summary>
/// Loads sheets for <see cref="SpriteVfxLibrary"/>: reading, decoding and halving run on the thread pool, the upload on the
/// thread that calls <see cref="TryFinish"/>, which must be the loop thread. Decoded pixels are let go after the upload.
/// </summary>
internal sealed class VfxSheetLoader(IGraphicsDevice device) : IDisposable
{
    private readonly Task<(DecodedImage Sheet, RectangleF[] Frames)>?[] _jobs = new Task<(DecodedImage, RectangleF[])>?[512];
    private readonly float[] _shrinks = new float[512];

    /// <summary>Gets how many jobs have not been taken by <see cref="TryFinish"/>.</summary>
    public int Pending { get; private set; }

    public bool IsLoading(int slot) => _jobs[slot] is not null;

    /// <summary>Starts loading the sheet of <paramref name="spec"/>, halved <paramref name="halvings"/> times.</summary>
    public void Start(int slot, ResolvedVfxClip spec, int halvings)
    {
        _shrinks[slot] = 1 << halvings;
        _jobs[slot] = Task.Run(() => Read(spec.SheetPath, spec.Frames, halvings));
        this.Pending++;
    }

    /// <summary>Waits until the job of <paramref name="slot"/> has ended, well or not.</summary>
    public void Wait(int slot)
    {
        if (_jobs[slot] is { } job)
        {
            _ = Task.WaitAny(job);
        }
    }

    /// <summary>
    /// Takes the job of <paramref name="slot"/> once it has ended and uploads its sheet. A sheet that could not be read is
    /// reported here and gives no clip.
    /// </summary>
    /// <returns><see langword="false"/> while there is nothing to take.</returns>
    public bool TryFinish(int slot, ResolvedVfxClip spec, out SpriteVfxLibrary.LoadedClip? clip)
    {
        clip = null;
        if (_jobs[slot] is not { IsCompleted: true } job)
        {
            return false;
        }

        _jobs[slot] = null;
        this.Pending--;
        if (!job.IsCompletedSuccessfully)
        {
            Console.Error.WriteLine($"[Vfx] Cannot load sheet '{spec.SheetPath}': {job.Exception?.GetBaseException().Message}");
            return true;
        }

        (DecodedImage sheet, RectangleF[] frames) = job.GetAwaiter().GetResult();
        Texture2D? texture = new(
            device.Gl,
            device.StateCache,
            (uint)sheet.Width,
            (uint)sheet.Height,
            TextureFormat.Rgba8,
            TextureFilter.Nearest,
            TextureWrap.ClampToEdge);
        try
        {
            texture.SetData(sheet.Pixels);
            clip = new SpriteVfxLibrary.LoadedClip(texture, frames, _shrinks[slot], spec);
            texture = null; // the clip's now
        }
        finally
        {
            texture?.Dispose();
        }

        return true;
    }

    /// <summary>Waits for the jobs still running and drops what they read.</summary>
    public void Dispose()
    {
        for (int slot = 0; slot < _jobs.Length; slot++)
        {
            this.Wait(slot);
            _ = _jobs[slot]?.Exception; // seen, so a broken sheet never reaches the finalizer unobserved
            _jobs[slot] = null;
        }

        this.Pending = 0;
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

    private static (DecodedImage Sheet, RectangleF[] Frames) Read(string path, RectangleF[] frames, int halvings)
    {
        using FileStream stream = File.OpenRead(path);
        DecodedImage sheet = ImageDecoder.Decode(stream);
        return halvings > 0 ? Halved(sheet, frames, halvings) : (sheet, frames);
    }

    private static int Shrunk(int size, int halvings)
    {
        for (int step = 0; step < halvings; step++)
        {
            size = (size + 1) / 2;
        }

        return size;
    }
}
