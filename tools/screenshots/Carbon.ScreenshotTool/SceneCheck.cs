// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud;

namespace Carbon.ScreenshotTool;

/// <summary>
/// What a world scenario asks to see, checked at the moment of the shot. The drivers stop waiting after a while, so a
/// window or a fight that never came would otherwise be saved as the plain world.
/// </summary>
internal static class SceneCheck
{
    /// <summary>Returns what is not on screen, or <see langword="null"/> when the scene is reached.</summary>
    /// <param name="options">The scenario's options.</param>
    /// <param name="state">The HUD state.</param>
    /// <param name="session">The session.</param>
    /// <param name="chatOffer">Whether chat holds an open invitation.</param>
    public static string? Missing(DesktopOptions options, HudUiState state, IWorldSession session, bool chatOffer)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(session);
        if (options.CaptureScene.Length > 0)
        {
            return $"the '{options.CaptureScene}' screen: the client entered the world";
        }

        if (options.UiPreview is { } preview && !UiPreviews.Knows(preview))
        {
            return $"unknown CARBON_UI_PREVIEW '{preview}'";
        }

        if (options.CaptureModal.Length > 0 && !IsModalOpen(options.CaptureModal, state))
        {
            return $"the '{options.CaptureModal}' window";
        }

        return (options.OpenPanel, options.OpenTrader, options.OpenFurnace) switch
        {
            ({ Length: > 0 }, _, _) when !state.ShowPlayerModal => "the player panel",
            (_, true, _) when session.Trading.ActiveTrader is null => "the trader window",
            (_, _, true) when session.Smelting.Active is null => "the furnace window",
            _ => MissingFromOthers(options, state, session, chatOffer),
        };
    }

    // The scenes that need the server or another player to answer.
    private static string? MissingFromOthers(DesktopOptions options, HudUiState state, IWorldSession session, bool chatOffer)
    {
        if (options.OpenRepair != RepairVenue.None && !state.Repair.IsOpen)
        {
            return "the repair window";
        }

        bool tradeShown = options.PlayerTradeAuto switch
        {
            "target" => state.TradeInvite is not null,
            "accept" => session.PlayerTrade.Active is { Phase: PlayerTradePhase.Locked },
            _ => true,
        };
        bool mailShown = options.MailAuto is not ("inbox" or "write" or "claim") || state.Mail is not null;
        bool partyShown = options.PartyCapture switch
        {
            null => true,
            "invite" => chatOffer,
            _ => state.Party is not null,
        };
        RiftView rift = session.Rift;
        bool riftShown = options.RiftCapture switch
        {
            null => true,
            "offer" => rift.Phase == RiftPhase.Offer,
            "room" => rift.IsRunning && rift.MonstersLeft > 0,
            "boss" => rift.IsRunning && rift.Room >= 4 && rift.MonstersLeft > 0,
            _ => rift.Phase == RiftPhase.Ended,
        };
        return !tradeShown ? "the player trade"
            : !mailShown ? "the mail window"
            : !partyShown ? "the party"
            : !riftShown ? "the rift moment"
            : null;
    }

    // chest, auction and sale_warning are staged by the commerce driver, which reports its own failure.
    private static bool IsModalOpen(string modal, HudUiState state) => modal switch
    {
        "settings" or "controls" or "audio" => state.ShowSettingsModal,
        "map" => state.ShowWorldMapModal,
        "pets" => state.ShowPetModal,
        "quests" or "elder" => state.ShowQuestModal,
        "inventory" or "character" or "skills" or "crafting" => state.ShowPlayerModal,
        "build" => state.BuildPalette.IsOpen,
        "festival" => state.ShowFestivalModal,
        "chest" or "auction" or "sale_warning" => true,
        _ => false,
    };
}
