// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Input;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Repair;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Gameplay.Repair;

/// <summary>
/// The scene's side of the repair window (ADR-028): <c>N</c> opens it at a player station, the blacksmith's trade window
/// opens it at the blacksmith, and clicks select one item or send its repair. The server validates and spends everything.
/// </summary>
/// <param name="session">World session.</param>
/// <param name="hud">HUD that draws the window.</param>
/// <param name="options">Desktop options (the screenshot tool's <c>CARBON_OPEN_REPAIR</c> and <c>CARBON_REPAIR_PREVIEW</c>).</param>
/// <param name="ui">The UI scale the window is drawn at (clicks are mapped onto its canvas).</param>
internal sealed class RepairInteraction(IWorldSession session, HudUiState hud, DesktopOptions options, UiScaleState ui)
{
    // Long enough for the window to have faded in before a screenshot is taken.
    private const int CaptureSettleFrames = 20;

    private readonly UiScaleState _ui = ui ?? throw new ArgumentNullException(nameof(ui));
    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudUiState _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly DesktopOptions _options = options ?? throw new ArgumentNullException(nameof(options));

    private int _openedFrame;

    /// <summary>Gets whether a screenshot should wait for the repair window (up to <paramref name="frame"/> 150).</summary>
    public bool IsCaptureWaiting(int frame) =>
        _options.OpenRepair != RepairVenue.None && frame < (_openedFrame == 0 ? 150 : _openedFrame + CaptureSettleFrames);

    /// <summary>Opens the window at a player station, or closes it when it is open (the <c>N</c> key).</summary>
    public void Toggle()
    {
        if (_hud.Repair.IsOpen)
        {
            _hud.Repair.Close();
            return;
        }

        this.Open(RepairVenue.Station);
    }

    /// <summary>Opens the window at <paramref name="venue"/>, closing any other window.</summary>
    public void Open(RepairVenue venue)
    {
        _hud.CloseAllModals();
        _hud.Repair.Open(venue);
    }

    /// <summary>Advances the animation; a screenshot run opens the window (and its preview) once the world is in.</summary>
    public void Update(float dt, int frame)
    {
        if (_options.OpenRepair != RepairVenue.None && _openedFrame == 0 && frame >= 30)
        {
            _openedFrame = frame;
            this.Open(_options.OpenRepair);
            this.StartPreview();
        }

        _hud.Repair.Update(dt, _session.Repair);
    }

    /// <summary>Handles a click or a held drag in the open window.</summary>
    public void HandleWindowInput(DesktopInputFrame input, int width, int height)
    {
        if (!_hud.Repair.IsOpen || !(input.LeftClickPressed || input.LeftMouseDown))
        {
            return;
        }

        // The window is laid out on the UI-scale canvas (docs/art/menu-ui.md rule 21): hit-test there.
        _ui.Resize(width, height);
        Vector2 mouse = _ui.ToCanvas(input.MouseScreenPosition);
        width = _ui.CanvasWidth;
        height = _ui.CanvasHeight;
        if (!input.LeftClickPressed)
        {
            _hud.Repair.Drag(mouse, width, height);
            return;
        }

        if (!RepairModalWidget.ContainsPoint(mouse, width, height))
        {
            _hud.Repair.Close();
            return;
        }

        switch (_hud.Repair.HandleClick(mouse, _session, width, height))
        {
            case RepairTarget.Close:
                _hud.Repair.Close();
                break;
            case RepairTarget.RepairFull:
                _ = _hud.Repair.TryStart(_session, _session, _session.Repair, partial: false);
                break;
            case RepairTarget.RepairPartial:
                _ = _hud.Repair.TryStart(_session, _session, _session.Repair, partial: true);
                break;
            case RepairTarget.None:
            case RepairTarget.Consumed:
            default:
                break;
        }
    }

    // CARBON_REPAIR_PREVIEW=work|success[:seconds]: plays (or freezes) the animation on the selected item. Visual only.
    private void StartPreview()
    {
        if (_options.RepairPreview is not string spec)
        {
            return;
        }

        string[] parts = spec.Split(':', 2);
        bool success = string.Equals(parts[0], "success", StringComparison.OrdinalIgnoreCase);
        float seconds = 0f;
        bool frozen = parts.Length == 2 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds);
        _ = _hud.Repair.Preview(_session, _session, success, seconds, frozen);
        Console.WriteLine($"[RepairPreview] {(success ? "success" : "work")} {(frozen ? $"frozen at {seconds.ToString(CultureInfo.InvariantCulture)} s" : "playing")}");
    }
}
