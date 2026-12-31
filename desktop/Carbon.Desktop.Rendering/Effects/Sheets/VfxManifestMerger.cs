// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Sheets;

/// <summary>
/// Merges base and mod <c>vfx.json</c> manifests and resolves each clip's spritesheet PNG path in reverse load order
/// without requiring an OpenGL context (ADR-069).
/// </summary>
internal static class VfxManifestMerger
{
    public static List<ResolvedVfxClip> Merge(
        VfxManifest? baseManifest,
        string? baseDirectory,
        IReadOnlyList<string>? overlayDirectories)
    {
        Dictionary<byte, (VfxClipEntry Entry, string DefiningDirectory)> merged = [];
        List<byte> order = [];

        if (baseManifest is not null && !string.IsNullOrWhiteSpace(baseDirectory))
        {
            AddManifestEntries(baseManifest, baseDirectory, merged, order);
        }

        if (overlayDirectories is not null)
        {
            for (int i = 0; i < overlayDirectories.Count; i++)
            {
                string dir = overlayDirectories[i];
                VfxManifest? overlay = VfxManifest.TryLoadFromDirectory(dir);
                if (overlay is not null)
                {
                    AddManifestEntries(overlay, dir, merged, order);
                }
            }
        }

        List<ResolvedVfxClip> resolved = new(order.Count);
        for (int i = 0; i < order.Count; i++)
        {
            byte id = order[i];
            (VfxClipEntry entry, string definingDir) = merged[id];
            string? sheetPath = ResolveSheetPath(entry.Sheet, definingDir, overlayDirectories);
            if (sheetPath is null)
            {
                continue;
            }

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
            resolved.Add(new ResolvedVfxClip(
                entry.Id,
                sheetPath,
                frames,
                origin,
                fps,
                entry.FrameCount / fps,
                entry.Additive,
                entry.Upright,
                defaultScale));
        }

        return resolved;
    }

    private static void AddManifestEntries(
        VfxManifest manifest,
        string directory,
        Dictionary<byte, (VfxClipEntry Entry, string DefiningDirectory)> merged,
        List<byte> order)
    {
        for (int i = 0; i < manifest.Clips.Count; i++)
        {
            VfxClipEntry entry = manifest.Clips[i];
            if (entry.Id == 0 ||
                string.IsNullOrWhiteSpace(entry.Sheet) ||
                entry.FrameCount <= 0 ||
                entry.FrameWidth <= 0 ||
                entry.FrameHeight <= 0 ||
                entry.Columns <= 0)
            {
                continue;
            }

            if (!merged.ContainsKey(entry.Id))
            {
                order.Add(entry.Id);
            }

            merged[entry.Id] = (entry, directory);
        }
    }

    private static string? ResolveSheetPath(
        string sheet,
        string definingDirectory,
        IReadOnlyList<string>? overlayDirectories)
    {
        string relSheet = sheet.Replace('/', Path.DirectorySeparatorChar);
        if (overlayDirectories is not null)
        {
            for (int o = overlayDirectories.Count - 1; o >= 0; o--)
            {
                string candidate = Path.Combine(overlayDirectories[o], relSheet);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        string fallback = Path.Combine(definingDirectory, relSheet);
        return File.Exists(fallback) ? fallback : null;
    }
}
