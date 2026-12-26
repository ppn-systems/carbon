// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Menu.Widgets;

namespace Carbon.Desktop.Scenes.Title;

/// <summary>How far the parts of the title have arrived: all of it at once, unless this is the first entrance.</summary>
internal readonly record struct TitleArrival(bool IsEntrance, float Elapsed)
{
    // The name, Singleplayer, Multiplayer, then the row of small buttons.
    private const int LastPart = 3;

    /// <summary>Gets whether every part has arrived.</summary>
    public bool IsComplete => !this.IsEntrance || this.Elapsed >= TitleEntrance.PartSeconds + (LastPart * TitleEntrance.StaggerSeconds);

    /// <summary>Gets how far the name has arrived, 0 to 1.</summary>
    public float Name => this.Of(0);

    /// <summary>Gets how far Singleplayer has arrived.</summary>
    public float Singleplayer => this.Of(1);

    /// <summary>Gets how far Multiplayer has arrived.</summary>
    public float Multiplayer => this.Of(2);

    /// <summary>Gets how far the row of small buttons has arrived.</summary>
    public float Row => this.Of(LastPart);

    private float Of(int part) => this.IsEntrance ? TitleEntrance.Arrival(this.Elapsed, part) : 1f;
}
