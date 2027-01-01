// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Scenes.Browsing.Worlds;

/// <summary>
/// Where the keyboard is on the world list page, with what the search box, the arrows, a click and a changed list do to
/// it and to the selected row.
/// </summary>
internal sealed class WorldListFocus(LocalWorldList worlds, MenuListView view, MenuButtonRing<WorldStop> ring, MenuTextField search)
{
    private int _listed = -1;

    /// <summary>Gets whether the focus is on the list.</summary>
    public bool IsOnList => ring.Is(WorldStop.List);

    /// <summary>Puts the focus back on the list, or on Create while there is no world to list.</summary>
    public void Return() => ring.Current = worlds.HasNone ? WorldStop.Create : WorldStop.List;

    /// <summary>Shows the list from the top, with the selected world in view, when it was listed again.</summary>
    public void Sync()
    {
        if (_listed != worlds.Version)
        {
            _listed = worlds.Version;
            view.Restart(worlds.Items.Count, worlds.SelectedIndex);
            if (ring.Is(WorldStop.List) || ring.Is(WorldStop.Create))
            {
                this.Return();
            }
        }
    }

    public void Tab(bool reverse)
    {
        ring.Move(reverse);
        search.IsFocused = ring.Is(WorldStop.Search);
    }

    // The search box takes the focus by a click too, so it is followed rather than only set.
    public void FollowSearch(in MenuFrame frame)
    {
        if (frame.LeftPressed)
        {
            search.IsFocused = search.Bounds.Contains(frame.Pointer);
        }

        if (search.IsFocused)
        {
            ring.Current = WorldStop.Search;
        }
        else if (ring.Is(WorldStop.Search))
        {
            this.Return();
        }
    }

    public void FollowArrows(in MenuFrame frame)
    {
        int step = frame.Keys.IsKeyPressed(Key.Down) ? 1 : frame.Keys.IsKeyPressed(Key.Up) ? -1 : 0;
        if (step != 0 && worlds.Items.Count > 0 && !search.IsFocused)
        {
            worlds.MoveSelection(step);
            view.Reveal(worlds.SelectedIndex);
            this.Return();
        }
    }

    /// <summary>Selects the clicked row.</summary>
    public void Choose(int index)
    {
        worlds.Select(index);
        view.Reveal(worlds.SelectedIndex);
        this.Return();
    }
}
