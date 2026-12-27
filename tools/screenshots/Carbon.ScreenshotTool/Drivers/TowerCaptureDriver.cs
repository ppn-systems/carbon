// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// Screenshot driver for the challenge tower (<c>CARBON_CAPTURE_TOWER=&lt;floor&gt;</c>): asks the Tower Keeper beside the
/// player for that floor with the REAL request of the tower window, then holds the capture until the floor's monsters stand
/// and the first second of the arena is over.
/// </summary>
/// <param name="setup">What the drivers are built from.</param>
internal sealed class TowerCaptureDriver(CaptureSetup setup) : CaptureDriver
{
    private const int FirstFrame = 60;
    private const int Settle = 90;
    private const int GiveUpFrame = 1800;
    private const string TowerWorld = "tower";

    private readonly byte _floor = byte.TryParse(setup.Words.Tower, out byte floor) ? floor : (byte)0;
    private readonly IWorldSession _session = setup.Session;
    private int _nextAsk = FirstFrame;
    private int _arrivedFrame = -1;

    public override bool IsCaptureWaiting(in CaptureFrame view) =>
        _floor > 0 && view.Frame < GiveUpFrame && (_arrivedFrame < 0 || view.Frame < _arrivedFrame + Settle);

    public override string? Failure => _floor > 0 && _arrivedFrame < 0 ? $"floor {_floor} of the tower" : null;

    public override void Update(int frame)
    {
        if (_floor == 0 || _arrivedFrame >= 0 || !_session.IsReady)
        {
            return;
        }

        if (string.Equals(_session.WorldId, TowerWorld, StringComparison.OrdinalIgnoreCase))
        {
            if (_session.Tower.View.MonstersLeft > 0)
            {
                _arrivedFrame = frame;
                Console.WriteLine($"[Tower] floor {_floor} with {_session.Tower.View.MonstersLeft} monsters");
            }
        }
        else if (frame >= _nextAsk)
        {
            ulong keeper = this.FindKeeper();
            if (keeper != 0UL)
            {
                _nextAsk = frame + 120;
                _ = _session.Tower.TrySend(TowerAction.Enter, keeper, _floor);
            }
        }
    }

    private ulong FindKeeper()
    {
        IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            if (remotes[i].Kind == EntityKind.Npc && (_session.GetNpcCapabilities(remotes[i].ArchetypeId) & NpcCapabilities.Tower) != 0)
            {
                return remotes[i].NetworkId;
            }
        }

        return 0UL;
    }
}
