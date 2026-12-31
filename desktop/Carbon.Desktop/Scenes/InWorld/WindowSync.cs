// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Automation;
using Carbon.Desktop.Gameplay.Storage;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Gameplay.Treasure;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;

namespace Carbon.Desktop.Scenes.InWorld;

/// <summary>
/// Keeps the HUD's windows in step with the session, once a frame and in one order, with the features between players
/// and the previews a capture asks for in their places.
/// </summary>
internal sealed class WindowSync
{
    private readonly IWorldSession _session;
    private readonly HudOverlayRenderer _hud;
    private readonly PlayerFeatures _players;
    private readonly TreasureInteraction _treasure;
    private readonly NearbyStorage _storage;
    private readonly SceneAutomation _automation;

    public WindowSync(
        IWorldSession session,
        HudOverlayRenderer hud,
        PlayerFeatures players,
        TreasureInteraction treasure,
        TraderSearch traders,
        AutomationOptions options)
    {
        _session = session;
        _hud = hud;
        _players = players;
        _treasure = treasure;
        _storage = new NearbyStorage(session.Storage, hud);
        _automation = new SceneAutomation(session, hud, traders, options);
    }

    /// <summary>Brings every window up to date; the windows that only a server has wait in singleplayer.</summary>
    public void Step(int frame, float dt)
    {
        HudUiState state = _hud.State;
        _hud.TradeWindow.Sync(_session, dt);
        _hud.FurnaceWindow.Sync(_session, dt);
        _storage.Sync();
        _hud.ChestWindow.Sync(_session, dt);
        if (!state.IsAlone)
        {
            _hud.GuildVaultWindow.Sync(_session, dt);
            _hud.AuctionWindow.Sync(_session, dt);
        }

        state.TreasureConfirmingGiveUp = _treasure.IsConfirmingGiveUp(state.FrameTime);
        _hud.BountyBoardWindow.Sync(_session, dt);
        _hud.InnBoardWindow.Sync(_session, dt);
        _hud.MailWindow.Sync(_session, dt);
        if (!state.IsAlone)
        {
            _players.Step(frame, dt);
        }

        _automation.Step(frame);
        _hud.RepairWindow.Sync(_session, dt);
    }

    /// <summary>Gets whether a capture still waits for one of the previews.</summary>
    public bool IsCaptureWaiting(int frame) => _automation.IsCaptureWaiting(frame) || _players.IsCaptureWaiting(frame);
}
