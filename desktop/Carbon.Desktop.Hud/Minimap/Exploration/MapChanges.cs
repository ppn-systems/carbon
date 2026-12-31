// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Minimap.Exploration;

/// <summary>What has changed in the bound map: whether it is to be redrawn and when it is to be saved.</summary>
internal sealed class MapChanges
{
    private const float AutoSaveIntervalSeconds = 8f;

    private bool _urgent;
    private float _saveCooldown;

    /// <summary>Gets a counter that steps whenever something drawn has changed.</summary>
    public int Revision { get; private set; }

    /// <summary>Gets whether the map holds something its file does not.</summary>
    public bool IsUnsaved { get; private set; }

    /// <summary>Notes a change that is drawn but not saved.</summary>
    public void Redraw() => this.Revision++;

    /// <summary>Notes explored ground, which is saved after a while.</summary>
    public void Explored()
    {
        this.IsUnsaved = true;
        this.Redraw();
    }

    /// <summary>Notes a mark the player set or cleared, which is saved at the next turn.</summary>
    public void Marked()
    {
        this.IsUnsaved = true;
        _urgent = true;
        _saveCooldown = 0f;
        this.Redraw();
    }

    /// <summary>Lets <paramref name="dt"/> seconds pass and gets whether it is time to save.</summary>
    public bool SaveDue(float dt)
    {
        if (!this.IsUnsaved)
        {
            return false;
        }

        _saveCooldown -= MathF.Max(0f, dt);
        return _urgent || _saveCooldown <= 0f;
    }

    /// <summary>Notes that nothing is left to save.</summary>
    public void Settle()
    {
        this.IsUnsaved = false;
        _urgent = false;
        _saveCooldown = AutoSaveIntervalSeconds;
    }
}
