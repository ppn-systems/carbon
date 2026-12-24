// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Rendering.Effects;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>Opens and closes the forge window, which needs a forge station in reach (ADR-024).</summary>
internal sealed class ForgeStation(
    IWorldSession session,
    Action<string, NoticeTone> notify,
    ForgeEnhancementVfx forgeVfx,
    HudUiState hudState,
    InventoryInputController inventoryInput,
    DesktopOptions options)
{
    private bool _previewStarted;

    /// <summary>
    /// Opens the forge enhancement window (ADR-024). This is the one entry point for every forge context: the
    /// <c>U</c> key, interacting at a placed Forge Anvil, and clicking any NPC whose spec has
    /// <c>NpcCapabilities.ForgeArtisan</c> (the sanctuary or a village blacksmith). The server accepts the enhance
    /// command near the same stations (<c>InventoryService.IsNearForgeStation</c>).
    /// </summary>
    /// <returns><see langword="true"/> when the window is open; <see langword="false"/> when no forge station is in reach.</returns>
    public bool Open()
    {
        if (!session.IsNearForgeStation())
        {
            notify(GameText.Get("forge.need_station"), NoticeTone.Warning);
            return false;
        }

        hudState.CloseAllModals();
        inventoryInput.ResetDragState();
        hudState.ShowForgeModal = true;
        return true;
    }

    public void Toggle()
    {
        if (hudState.ShowForgeModal)
        {
            hudState.ShowForgeModal = false;
            return;
        }

        _ = this.Open();
    }

    /// <summary>
    /// Opens the forge window and freezes its animation on one outcome for screenshot review (<c>CARBON_FORGE_PREVIEW</c>).
    /// Visual only: no request is sent, so it cannot change any item.
    /// </summary>
    public void StartPreviewOnce()
    {
        if (options.ForgePreview is not string spec || _previewStarted)
        {
            return;
        }

        _previewStarted = true;
        string[] parts = spec.Split(':', 2, StringSplitOptions.TrimEntries);
        EnhancementOutcome outcome = parts[0].ToUpperInvariant() switch
        {
            "SUCCESS" => EnhancementOutcome.Success,
            "NOCHANGE" => EnhancementOutcome.NoChange,
            "DOWNGRADE" => EnhancementOutcome.Downgrade,
            "DESTROYED" => EnhancementOutcome.Destroyed,
            _ => EnhancementOutcome.None,
        };
        float seconds = 0f;
        bool frozen = parts.Length == 2 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds);
        hudState.ShowForgeModal = true;
        forgeVfx.Preview(outcome, seconds, frozen);
        Console.WriteLine($"[ForgePreview] {outcome} {(frozen ? $"frozen at {seconds.ToString(CultureInfo.InvariantCulture)} s" : "playing")}");
    }
}
