// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.App.Abstractions.Session;
using Carbon.Contracts.Maps.Building;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// Does a piece of work before a capture (<c>CARBON_CAPTURE_ACT=&lt;work&gt;[:frames][*]</c>), so the act is on screen: ordinary
/// requests, so the server decides what happens. The work is <c>till</c>, <c>sow</c>, <c>water</c>, <c>build</c>, <c>fell</c>
/// <c>door</c> or <c>open</c> (a press with what lies in slot 1 of the hotbar, as for a bag); <c>place.&lt;StructureKind&gt;</c> puts that piece on the tile east, with the hammer in slot 1; <c>:frames</c> is how long after the last request the capture is taken, and <c>*</c> keeps doing the work
/// on further tiles, for a companion; <c>-north</c> after the work does it to the tile north. The hotbar holds the hoe, the seeds, the can and the hammer in slots 1 to 4.
/// </summary>
internal sealed class ActCaptureDriver : CaptureDriver
{
    private const int FirstFrame = 60;

    /// <summary>Frames between two requests, longer than the longest act.</summary>
    private const int Step = 75;
    /// <summary>A companion repeats a single act this often, so it is mostly caught at it.</summary>
    private const int ShortStep = 24;
    private const int Rows = 3;

    private readonly IWorldSession _session;
    private readonly string _work;
    private readonly int _delay;
    private readonly bool _again;
    private readonly bool _north;
    private readonly StructureKind _piece;
    private readonly int _steps;
    private int _done;
    private int _last = -1;
    private int _tileX;
    private int _tileY;

    public ActCaptureDriver(IWorldSession session, string? requested)
    {
        _session = session;
        string value = requested ?? string.Empty;
        _again = value.EndsWith('*');
        string[] parts = value.TrimEnd('*').Split(':');
        _north = parts[0].EndsWith("-north", StringComparison.Ordinal);
        _work = _north ? parts[0][..^"-north".Length] : parts[0];
        if (_work.StartsWith("place.", StringComparison.Ordinal))
        {
            _piece = Enum.Parse<StructureKind>(_work["place.".Length..]);
            _work = "place";
        }

        _delay = parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 9;
        _steps = _work switch
        {
            "till" or "build" or "door" or "place" or "open" => 1,
            "sow" or "fell" => 2,
            "water" => 3,
            "" => 0,
            _ => throw new ArgumentException($"unknown work '{_work}'", nameof(requested)),
        };
    }

    /// <summary>Once per frame: sends the next request when it is due.</summary>
    public override void Update(int frame)
    {
        if (_steps == 0 || (_done >= _steps && !_again) || frame < FirstFrame || (frame - FirstFrame) % (_again && _steps == 1 ? ShortStep : Step) != 0)
        {
            return;
        }

        int step = _done % _steps;
        if (step == 0)
        {
            Vector2 at = _session.LocalPlayerInterpolatedPosition / _session.ChunkWorld.TileSize;
            _tileX = (int)MathF.Floor(at.X) + (_north ? 0 : 1);
            _tileY = (int)MathF.Floor(at.Y) + (_north ? -1 : (((_done / _steps) + 1) % Rows) - 1);
        }

        if (this.Send(step))
        {
            _done++;
            _last = frame;
            Console.WriteLine($"[Subject] {_work} step {step + 1}/{_steps} at frame {frame}");
        }
    }

    /// <summary>Gets whether the capture should still wait for the work.</summary>
    public override bool IsCaptureWaiting(in CaptureFrame view) => _steps != 0 && view.Frame < 900 && (_done < _steps || view.Frame < _last + _delay);

    /// <summary>Gets what was asked for and not done, or <see langword="null"/>.</summary>
    public override string? Failure => _done < _steps ? $"work '{_work}' was not done" : null;

    private bool Send(int step) => _work switch
    {
        "till" => this.Till(),
        "sow" => step == 0 ? this.Till() : this.Farm(1, _session.Farming.TryPlant),
        "water" => step == 0 ? this.Till() : step == 1 ? this.Farm(1, _session.Farming.TryPlant) : this.Farm(2, _session.Farming.TryWater),
        "build" => this.Build(),
        "place" => this.Place(0, _piece),
        "fell" => step == 0 ? this.Build() : this.Fell(),
        "open" => this.Open(),
        _ => this.Door(),
    };

    private bool Open()
    {
        _session.Bag.SelectHotbarSlot(0);
        return _session.TryTriggerPrimaryAction(_session.LocalPlayerInterpolatedPosition + new Vector2(_session.ChunkWorld.TileSize, 0f));
    }

    private bool Farm(int slot, Func<int, int, bool> verb)
    {
        _session.Bag.SelectHotbarSlot((byte)slot);
        return verb(_tileX, _tileY);
    }

    private bool Till() => this.Place(0, StructureKind.FarmPlot);

    private bool Build() => this.Place(3, StructureKind.WoodWall);

    private bool Place(int slot, StructureKind kind)
    {
        _session.Bag.SelectHotbarSlot((byte)slot);
        return _session.Building.TryPlaceStructure(_tileX, _tileY, kind);
    }

    private bool Fell()
    {
        Vector2 aim = new Vector2(_tileX + 0.5f, _tileY + 0.5f) * _session.ChunkWorld.TileSize;
        return _session.Building.TryDemolishStructure(aim);
    }

    // The door of the house the scenario stands in front of is a step or two north of the spawn.
    private bool Door()
    {
        Vector2 at = _session.LocalPlayerInterpolatedPosition / _session.ChunkWorld.TileSize;
        return _session.Building.TryToggleDoor((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y) - 1);
    }
}
