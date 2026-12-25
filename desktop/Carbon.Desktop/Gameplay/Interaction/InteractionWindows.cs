// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Desktop.Hud;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>The one place that knows which window serves an <see cref="InteractionKind"/>.</summary>
/// <param name="session">World session.</param>
/// <param name="hud">HUD that draws the windows.</param>
/// <param name="openForge">Opens the forge window; returns whether it opened.</param>
/// <param name="openBountyBoard">Opens the bounty board at a tile; returns whether it opened.</param>
internal sealed class InteractionWindows(
    IWorldSession session,
    HudOverlayRenderer hud,
    Func<bool> openForge,
    Func<int, int, bool>? openBountyBoard) : IWindowOpener
{
    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly Func<bool> _openForge = openForge ?? throw new ArgumentNullException(nameof(openForge));

    /// <inheritdoc/>
    public bool TryOpen(in InteractionTarget target)
    {
        switch (target.Kind)
        {
            case InteractionKind.Forge:
                return _openForge();
            case InteractionKind.Auction:
                return _session.Auction.TryOpen();
            case InteractionKind.BountyBoard:
                return openBountyBoard is not null && openBountyBoard(target.TileX, target.TileY);
            case InteractionKind.SkillMaster:
                _hud.State.SkillMasterNpcNetworkId = target.NetworkId;
                _hud.State.ShowSkillMasterModal = true;
                return true;
            case InteractionKind.LuckyWheel:
                _hud.LuckyWheelWindow.Open(_session, target.NetworkId);
                return true;
            case InteractionKind.Tower:
                _hud.TowerWindow.Open(_session, target.NetworkId);
                return true;
            case InteractionKind.Quest:
                _hud.State.OpenQuests(target.NetworkId);
                return true;
            case InteractionKind.Festival:
                _hud.State.OpenFestival(target.NetworkId);
                return true;
            case InteractionKind.Rift:
                _hud.RiftWindow.Open(_session, target.NetworkId);
                return true;
            case InteractionKind.Waystone:
                _hud.WaystoneWindow.Open(_session, _session.WorldId, target.TileX, target.TileY);
                return true;
            case InteractionKind.None:
            case InteractionKind.PickUp:
            case InteractionKind.PickUpFull:
            case InteractionKind.Trade:
            case InteractionKind.OpenDoor:
            case InteractionKind.CloseDoor:
            case InteractionKind.Portal:
            case InteractionKind.Furnace:
            case InteractionKind.Chest:
            case InteractionKind.EnterCave:
            case InteractionKind.ExitCave:
            case InteractionKind.GuildVault:
            case InteractionKind.Mailbox:
            case InteractionKind.FarmPlant:
            case InteractionKind.FarmWater:
            case InteractionKind.FarmFill:
            case InteractionKind.FarmHarvest:
            case InteractionKind.FarmClear:
            case InteractionKind.Shrine:
            default:
                return false;
        }
    }
}
