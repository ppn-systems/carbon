// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.Composition;

namespace Carbon.Desktop.Scenes.InWorld;

/// <summary>
/// Carries what the session has changed or has to say to the two renderers: notices to the HUD, changed chunks to the
/// world and the minimap.
/// </summary>
internal sealed class SessionFeeds(
    IWorldSession session,
    MenuNotice fileNotices,
    ScreenshotKeeper screenshots,
    WorldSceneRenderer world,
    HudMap map,
    ToastFeedWidget toasts,
    WorldSoundDirector? sound)
{
    private readonly List<(int ChunkX, int ChunkY)> _dirtyChunks = new(16);
    private readonly List<(int ChunkX, int ChunkY)> _meshChunks = new(16);
    private readonly List<(int ChunkX, int ChunkY)> _tileChunks = new(4);
    private readonly List<HudNotice> _notices = new(16);

    /// <summary>Takes everything that waits and hands it on; once a frame.</summary>
    public void Flush()
    {
        if (fileNotices.Take() is { } fileNotice)
        {
            toasts.Push(fileNotice, NoticeTone.Warning);
        }

        this.FlushChunks();

        while (screenshots.TryTakeNotice(out HudNotice picture))
        {
            toasts.Push(picture.Text, picture.Tone);
        }

        _notices.Clear();
        session.Events.DrainHudNotifications(_notices);
        for (int i = 0; i < _notices.Count; i++)
        {
            toasts.Push(_notices[i].Text, _notices[i].Tone);
            sound?.OnNotification();
        }
    }

    private void FlushChunks()
    {
        _dirtyChunks.Clear();
        session.ChunkChanges.DrainDirtyChunks(_dirtyChunks);
        for (int i = 0; i < _dirtyChunks.Count; i++)
        {
            (int cx, int cy) = _dirtyChunks[i];
            world.InvalidateChunk(cx, cy);
            map.Invalidate(cx, cy);
        }

        _dirtyChunks.Clear();
        _meshChunks.Clear();
        _tileChunks.Clear();
        session.ChunkChanges.DrainChangedChunks(_dirtyChunks, _meshChunks, _tileChunks);
        for (int i = 0; i < _dirtyChunks.Count; i++)
        {
            (int cx, int cy) = _dirtyChunks[i];
            map.Invalidate(cx, cy);
        }

        for (int i = 0; i < _meshChunks.Count; i++)
        {
            (int cx, int cy) = _meshChunks[i];
            world.InvalidateMesh(cx, cy);
        }

        for (int i = 0; i < _tileChunks.Count; i++)
        {
            (int cx, int cy) = _tileChunks[i];
            world.InvalidateMesh(cx, cy, ownTile: true);
        }
    }
}
