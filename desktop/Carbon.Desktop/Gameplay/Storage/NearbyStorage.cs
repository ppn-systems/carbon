// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Storage;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;

namespace Carbon.Desktop.Gameplay.Storage;

/// <summary>
/// The chests around the player, whichever window is open (ADR-123): which of them the server is asked to count, the answer
/// to a quick stack and a chest the player may no longer open.
/// </summary>
/// <param name="session">World session.</param>
/// <param name="hud">HUD that says the answers.</param>
internal sealed class NearbyStorage(IWorldSession session, HudOverlayRenderer hud)
{
    /// <summary>Takes the frame's step, before the chest window follows the server.</summary>
    public void Sync()
    {
        IChestSession storage = session.Storage;
        if (storage.TryTakeAccessLost())
        {
            hud.Toasts.Push(GameText.Get("chest.access_lost"), NoticeTone.Warning);
        }

        storage.WatchStorage(
            hud.PlayerWindow.IsOpen && hud.PlayerWindow.ActiveTab == PlayerModalTab.Crafting ? StorageWatchPurpose.Crafting
            : hud.State.IsBuildPaletteShown ? StorageWatchPurpose.Building
            : StorageWatchPurpose.None);
        if (storage.TryTakeQuickStack() is { } moved)
        {
            hud.Toasts.Push(
                moved > 0 ? GameText.Plural("inventory.quick_stacked", moved) : GameText.Get("inventory.quick_stack_none"),
                moved > 0 ? NoticeTone.Info : NoticeTone.Warning);
        }
    }
}
