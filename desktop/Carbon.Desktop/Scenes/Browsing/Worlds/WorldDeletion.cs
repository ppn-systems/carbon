// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Scenes.Menus;

namespace Carbon.Desktop.Scenes.Browsing.Worlds;

/// <summary>The question asked before the selected world is deleted, and what its answer does.</summary>
internal sealed class WorldDeletion(LocalWorldList worlds, MenuDeleteQuestion question, Action<MenuStatus> status)
{
    public void Ask(string name)
    {
        status(MenuStatus.None);
        question.Open(
            GameText.Get("singleplayer.delete"),
            GameText.Format("singleplayer.status.confirm_delete", new TextArg("name", name)),
            GameText.Get("singleplayer.confirm_delete"),
            GameText.Get("singleplayer.cancel"));
    }

    public void Answer(MenuFormAction answer)
    {
        if (answer == MenuFormAction.Submit)
        {
            status(worlds.DeleteSelected());
        }
    }
}
