// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Fishing.S2C;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Simulation.Fishing;

namespace Carbon.Desktop.Networking.Player.Activities;

/// <summary>
/// One contest as this client plays it (ADR-208 D3): the shared rule stepped by the frame's clock from the player's own
/// button, and the steps that are still to be sent.
/// </summary>
internal sealed class FishFightPlay
{
    // Five packets a second.
    private const float SendSeconds = 0.2f;

    // A hitch is caught up over a few frames, so that the picture moves through it.
    private const int MostStepsPerFrame = 8;
    private const int Bits = 64;

    private readonly FishFightSetup _setup;
    private readonly ulong[] _held;
    private FishFightState _previous;
    private FishFightState _current;
    private float _owed;
    private float _sinceSent;
    private int _sent;

    public FishFightPlay(FishFightSetup setup)
    {
        _setup = setup ?? throw new ArgumentNullException(nameof(setup));
        _held = new ulong[(setup.MaxSteps / Bits) + 2];
        _current = _previous = FishFightRule.Start(setup);
    }

    public FishFightView View => new(_setup, _previous, _current, _current.Outcome == FishFightOutcome.Running ? Math.Clamp(_owed, 0f, 1f) : 1f);

    /// <summary>Reads the start the server sent; the packet's rows are copied, for the packet goes back to its pool.</summary>
    public static FishFightSetup Read(FishFightStartedEvent packet)
    {
        ReadOnlySpan<FishMoveWire> rows = packet.Moves.Span;
        FishMove[] moves = new FishMove[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            moves[i] = new FishMove(rows[i].Target, rows[i].Steps);
        }

        return new FishFightSetup
        {
            ZoneSize = packet.ZoneSize,
            MarkStart = packet.MarkStart,
            GaugeStart = packet.GaugeStart,
            Fill = packet.Fill,
            Drain = packet.Drain,
            GraceSteps = packet.GraceSteps,
            MaxSteps = packet.MaxSteps,
            Rise = packet.Rise,
            Fall = packet.Fall,
            TopSpeed = packet.TopSpeed,
            Bounce = packet.Bounce,
            Moves = moves,
        };
    }

    /// <summary>Plays the steps that fit into <paramref name="seconds"/> with the button as it is.</summary>
    /// <returns><see langword="true"/> in the call that decided the contest.</returns>
    public bool Advance(float seconds, bool held)
    {
        _sinceSent += seconds;
        if (_current.Outcome != FishFightOutcome.Running)
        {
            return false;
        }

        _owed += seconds * FishFightRule.StepsPerSecond;
        for (int i = 0; i < MostStepsPerFrame && _owed >= 1f && _current.Outcome == FishFightOutcome.Running; i++)
        {
            _previous = _current;
            if (held)
            {
                _held[_current.Step / Bits] |= 1UL << (_current.Step % Bits);
            }

            FishFightRule.Step(_setup, ref _current, held);
            _owed -= 1f;
        }

        return _current.Outcome != FishFightOutcome.Running;
    }

    /// <summary>Takes the steps to send now, if it is time: the next ones after those already taken.</summary>
    public bool TryTakeBatch(bool decided, out ushort first, out byte count, out ulong held)
    {
        (first, count, held) = (0, 0, 0UL);
        int pending = _current.Step - _sent;
        if (pending <= 0 || (!decided && _sinceSent < SendSeconds))
        {
            return false;
        }

        first = (ushort)_sent;
        count = (byte)Math.Min(pending, Bits);
        for (int i = 0; i < count; i++)
        {
            int step = _sent + i;
            held |= ((_held[step / Bits] >> (step % Bits)) & 1UL) << i;
        }

        _sent += count;
        _sinceSent = 0f;
        return true;
    }

    /// <summary>The server took nothing from step <paramref name="first"/> on: send it again.</summary>
    public void Rewind(int first) => _sent = Math.Min(_sent, first);
}
