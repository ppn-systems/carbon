// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Crafting.Gems;

namespace Carbon.Desktop.Hud.Crafting.Drilling;

/// <summary>
/// One press of the drill as the window lives it (ADR-197 D9): the piece is shown as it was while the bit bores, then the
/// hit or the miss plays once the answer is in, and the sentence of it stays until the next press, another piece or a
/// closed window. It draws nothing.
/// </summary>
internal sealed class DrillPress
{
    /// <summary>Seconds a struck socket plays.</summary>
    public const float StruckSeconds = 0.9f;

    // A single attempt is short; a long series bores longer, and never past two seconds.
    private const float BoreOne = 0.7f;
    private const float BoreTen = 1.1f;
    private const float BoreHundred = 1.6f;
    private const float BiteSeconds = 0.3f;

    private int _slot = -1;
    private uint _serial;
    private float _boreFor;
    private float _bite;

    /// <summary>Raised on each sound beat of the drill.</summary>
    public event Action<ForgeSfxCue>? Cue;

    /// <summary>Gets what the press was offered, as the socket stays while the bit bores.</summary>
    public GemPlan Held { get; private set; }

    /// <summary>Gets whether the bit bores, waiting for the answer and its own time.</summary>
    public bool IsBoring { get; private set; }

    /// <summary>Gets whether a hit or a miss plays.</summary>
    public bool IsStriking { get; private set; }

    /// <summary>Gets whether a press plays, so another waits.</summary>
    public bool IsActive => this.IsBoring || this.IsStriking;

    /// <summary>Gets the seconds the shown part has played.</summary>
    public float Time { get; private set; }

    /// <summary>Gets the answer of the last press once it has struck, or null.</summary>
    public DrillSeriesView? Told { get; private set; }

    /// <summary>Gets whether the last struck press opened its socket.</summary>
    public bool Opened => this.Told is { Opened: true };

    /// <summary>Takes the press of at most <paramref name="attempts"/> attempts on the piece of <paramref name="plan"/>.</summary>
    /// <param name="slot">Slot of the piece.</param>
    /// <param name="plan">What the window offered.</param>
    /// <param name="attempts">Most attempts asked for.</param>
    /// <param name="serial">The session's count of drill answers when the press went out.</param>
    public void Begin(int slot, in GemPlan plan, int attempts, uint serial)
    {
        (_slot, _serial) = (slot, serial);
        this.Held = plan;
        _boreFor = attempts >= 100 ? BoreHundred : attempts >= 10 ? BoreTen : BoreOne;
        _bite = 0f;
        this.Time = 0f;
        this.Told = null;
        this.IsStriking = false;
        this.IsBoring = true;
        this.Cue?.Invoke(ForgeSfxCue.ChargeStart);
    }

    /// <summary>Follows the clock and the session: the answer strikes once the bit has bored long enough.</summary>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="serial">The session's count of drill answers.</param>
    /// <param name="answer">The session's last answer.</param>
    public void Step(float dt, uint serial, DrillSeriesView answer)
    {
        if (!this.IsActive)
        {
            return;
        }

        this.Time += dt;
        if (this.IsStriking)
        {
            this.IsStriking = this.Time < StruckSeconds;
            return;
        }

        if (serial != _serial && answer == DrillSeriesView.None)
        {
            // Refused: the notices say why, and the bit stops without a hit or a miss.
            this.IsBoring = false;
            return;
        }

        _bite += dt;
        if (_bite >= BiteSeconds)
        {
            _bite = 0f;
            this.Cue?.Invoke(ForgeSfxCue.HammerStrike);
        }

        if (this.Time >= _boreFor && serial != _serial)
        {
            this.Told = answer;
            this.Time = 0f;
            this.IsBoring = false;
            this.IsStriking = true;
            this.Cue?.Invoke(answer.Opened ? ForgeSfxCue.SuccessChime : ForgeSfxCue.DullClank);
        }
        else if (this.Time > _boreFor + 5f)
        {
            // No answer came: the bit stops.
            this.IsBoring = false;
        }
    }

    /// <summary>Gets whether the piece in <paramref name="slot"/> is the one the press is about.</summary>
    public bool IsAbout(int slot) => slot == _slot && slot >= 0;

    /// <summary>Forgets the press: another piece, another tab or a closed window.</summary>
    public void Forget()
    {
        _slot = -1;
        this.IsBoring = false;
        this.IsStriking = false;
        this.Told = null;
    }
}
