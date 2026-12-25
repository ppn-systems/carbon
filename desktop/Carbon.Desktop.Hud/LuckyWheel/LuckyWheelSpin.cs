// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;
using Carbon.Items.Definitions;
using Carbon.Items.LuckyWheel;

namespace Carbon.Desktop.Hud.LuckyWheel;

/// <summary>
/// The wheel's state between frames: the spin animation toward the server's rolled wedges, the showcase, the refusal
/// flash and the audio cues they raise. It draws nothing; <see cref="LuckyWheelModalWidget"/> reads it.
/// </summary>
internal sealed class LuckyWheelSpin
{
    private readonly byte[] _activeWedges = new byte[32];
    private int _activeWedgeCount;
    private int _highlightWedgeIndex = -1;

    private uint _observedSerial;
    private bool _serialPrimed;
    private bool _isSpinning;
    private bool _showShowcase;
    private float _spinElapsed;
    private float _spinDuration = 3.2f;
    private float _spinStartAngle;
    private float _spinTargetAngle;
    private float _wheelAngle;
    private float _lastAnimTime = -1f;
    private float _flapperKick;
    private float _errorFlashTimer;
    private LuckyWheelError _activeError;
    private bool _tooFast;
    private int _errorContextValue;
    private byte _askedSpins = 1;
    private int _lastPegIndex = -1;

    // Frame-accurate audio flags drained by the scene.
    private bool _audioPegTick;
    private bool _audioSpinStarted;
    private bool _audioSpinLanded;
    private bool _audioJackpotLanded;
    private bool _audioSpinRefused;

    /// <summary>Gets whether the wheel is currently playing a spin deceleration animation.</summary>
    public bool IsSpinning => _isSpinning;

    /// <summary>Gets whether the post-spin reward showcase card is open over the wheel.</summary>
    public bool IsShowcaseOpen => _showShowcase;

    /// <summary>Gets the wedges of the last spin, in the order the server rolled them.</summary>
    public ReadOnlySpan<byte> Wedges => _activeWedges.AsSpan(0, _activeWedgeCount);

    /// <summary>Gets the rarest wedge of the last spin, or -1.</summary>
    public int HighlightWedgeIndex => _highlightWedgeIndex;

    public float WheelAngle => _wheelAngle;

    /// <summary>Gets how far the pointer flapper is kicked, 0 to 1.</summary>
    public float FlapperKick => _flapperKick;

    /// <summary>Gets the refusal still flashing, or <see cref="LuckyWheelError.None"/>.</summary>
    public LuckyWheelError FlashingError => _errorFlashTimer > 0f ? _activeError : LuckyWheelError.None;

    /// <summary>Gets whether the flashing refusal is the server's rate limit.</summary>
    public bool TooFast => _tooFast;

    public int ErrorContextValue => _errorContextValue;

    /// <summary>Closes the reward showcase.</summary>
    public void DismissShowcase() => _showShowcase = false;

    /// <summary>Puts the showcase and any refusal away before a new request of <paramref name="spins"/> spins.</summary>
    public void ClearForRequest(byte spins)
    {
        _askedSpins = spins;
        _showShowcase = false;
        _activeError = LuckyWheelError.None;
    }

    /// <summary>Takes the server's latest outcome and moves the wheel on to <paramref name="animTime"/>.</summary>
    public void Advance(IWorldReadModel world, LuckyWheelTable table, float animTime)
    {
        float dt = _lastAnimTime < 0f ? 0f : Math.Clamp(animTime - _lastAnimTime, 0f, 0.1f);
        _lastAnimTime = animTime;

        this.SyncServerOutcome(world, table);
        this.StepAnimation(dt, table);
    }

    /// <summary>Resets transient showcase/error state when the player opens the Fortune Teller's wheel.</summary>
    public void Reset(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _observedSerial = world.LuckyWheel.ResultSerial;
        _serialPrimed = true;
        _isSpinning = false;
        _showShowcase = false;
        _activeError = LuckyWheelError.None;
        _errorFlashTimer = 0f;
        _flapperKick = 0f;
        _lastAnimTime = -1f;
    }

    /// <summary>Skips an active spin animation (or dismisses the reward showcase) on Escape; returns <see langword="true"/> when consumed.</summary>
    public bool HandleEscape(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (_isSpinning)
        {
            this.Finish(world.Items.Rules.LuckyWheel);
            return true;
        }

        if (_showShowcase)
        {
            _showShowcase = false;
            return true;
        }

        return false;
    }

    /// <summary>Drains one-shot audio flags produced since the last frame.</summary>
    public void ConsumeAudioFlags(
        out bool pegTick,
        out bool spinStarted,
        out bool spinLanded,
        out bool jackpotLanded,
        out bool spinRefused)
    {
        pegTick = _audioPegTick;
        spinStarted = _audioSpinStarted;
        spinLanded = _audioSpinLanded;
        jackpotLanded = _audioJackpotLanded;
        spinRefused = _audioSpinRefused;
        _audioPegTick = false;
        _audioSpinStarted = false;
        _audioSpinLanded = false;
        _audioJackpotLanded = false;
        _audioSpinRefused = false;
    }

    private void SyncServerOutcome(IWorldReadModel world, LuckyWheelTable table)
    {
        uint serial = world.LuckyWheel.ResultSerial;
        if (!_serialPrimed)
        {
            _observedSerial = serial;
            _serialPrimed = true;
            return;
        }

        if (serial == _observedSerial)
        {
            return;
        }

        _observedSerial = serial;
        LuckyWheelOutcomeView outcome = world.LuckyWheel.LastResult;
        if (!outcome.Succeeded || !table.IsConfigured || table.Wedges.Length == 0)
        {
            _isSpinning = false;
            _showShowcase = false;
            _activeError = outcome.Error == LuckyWheelError.None ? LuckyWheelError.InvalidRequest : outcome.Error;
            _tooFast = outcome.Status == OpStatus.RateLimited;
            _errorContextValue = this.NeededFor(outcome.Error, table);
            _errorFlashTimer = 2.4f;
            _audioSpinRefused = true;
            return;
        }

        ReadOnlySpan<byte> rolled = outcome.Wedges;
        int copyCount = Math.Min(rolled.Length, _activeWedges.Length);
        if (copyCount <= 0)
        {
            return;
        }

        int bestWedge = rolled[0] % table.Wedges.Length;
        ItemRarity bestRarity = table.Wedges[bestWedge].Rarity;
        for (int i = 0; i < copyCount; i++)
        {
            byte clamped = (byte)(rolled[i] % table.Wedges.Length);
            _activeWedges[i] = clamped;
            ItemRarity r = table.Wedges[clamped].Rarity;
            if (r > bestRarity)
            {
                bestRarity = r;
                bestWedge = clamped;
            }
        }

        _activeWedgeCount = copyCount;
        _highlightWedgeIndex = bestWedge;
        _activeError = LuckyWheelError.None;
        _showShowcase = false;

        // Calculate clockwise target angle so bestWedge lands centered under 12-o'clock (-PI / 2).
        int n = table.Wedges.Length;
        float wedgeSpan = MathF.Tau / n;
        float desiredMod = (n - bestWedge) % n * wedgeSpan;
        float jitterSign = (serial & 1U) == 0U ? 1f : -1f;
        float jitter = jitterSign * ((serial % 5U) + 1U) * 0.032f * wedgeSpan;
        desiredMod = NormalizeAngle(desiredMod + jitter);

        float currentNorm = NormalizeAngle(_wheelAngle);
        float deltaMod = NormalizeAngle(desiredMod - currentNorm);
        int extraTurns = copyCount > 1 ? 6 : 5;

        _spinStartAngle = currentNorm;
        _wheelAngle = currentNorm;
        _spinTargetAngle = currentNorm + (extraTurns * MathF.Tau) + deltaMod;
        _spinElapsed = 0f;
        _spinDuration = copyCount > 1 ? 3.55f : 3.15f;
        _isSpinning = true;
        _lastPegIndex = ComputePegIndex(_wheelAngle, n);
        _audioSpinStarted = true;
    }

    // A refusal carries no spin count: what was missing follows from what this client asked for.
    private int NeededFor(LuckyWheelError error, LuckyWheelTable table) => error switch
    {
        LuckyWheelError.InsufficientTickets => table.GetTicketCost(_askedSpins),
        LuckyWheelError.InventoryFull => _askedSpins,
        LuckyWheelError.None or LuckyWheelError.NotConfigured or LuckyWheelError.BagFrozen or LuckyWheelError.OutOfRange
            or LuckyWheelError.WalletCapReached or LuckyWheelError.InvalidRequest or _ => 1,
    };

    private void StepAnimation(float dt, LuckyWheelTable table)
    {
        if (_errorFlashTimer > 0f)
        {
            _errorFlashTimer = MathF.Max(0f, _errorFlashTimer - dt);
        }

        if (_flapperKick > 0f)
        {
            _flapperKick = MathF.Max(0f, _flapperKick - (dt * 8.5f));
        }

        if (!_isSpinning)
        {
            return;
        }

        if (!table.IsConfigured || table.Wedges.Length == 0)
        {
            _isSpinning = false;
            return;
        }

        _spinElapsed += dt;
        float t = Math.Clamp(_spinElapsed / _spinDuration, 0f, 1f);
        // Quintic ease-out: brisk casino launch followed by suspenseful rim-crawling deceleration.
        float inv = 1f - t;
        float eased = 1f - (inv * inv * inv * inv * inv);
        _wheelAngle = _spinStartAngle + ((_spinTargetAngle - _spinStartAngle) * eased);

        int pegIndex = ComputePegIndex(_wheelAngle, table.Wedges.Length);
        if (pegIndex != _lastPegIndex)
        {
            _lastPegIndex = pegIndex;
            _flapperKick = 1f;
            _audioPegTick = true;
        }

        if (t >= 1f)
        {
            this.Finish(table);
        }
    }

    public void Finish(LuckyWheelTable table)
    {
        _wheelAngle = NormalizeAngle(_spinTargetAngle);
        _isSpinning = false;
        _showShowcase = _activeWedgeCount > 0;
        _flapperKick = 0.65f;
        _audioSpinLanded = true;

        bool jackpot = false;
        if (table.IsConfigured)
        {
            for (int i = 0; i < _activeWedgeCount; i++)
            {
                int idx = _activeWedges[i];
                if ((uint)idx < (uint)table.Wedges.Length && (table.Wedges[idx].IsJackpot || table.Wedges[idx].Rarity >= ItemRarity.Epic))
                {
                    jackpot = true;
                    break;
                }
            }
        }

        _audioJackpotLanded = jackpot;
    }

    public void Refuse(LuckyWheelError error, int contextValue)
    {
        _tooFast = false;
        _activeError = error;
        _errorContextValue = contextValue;
        _errorFlashTimer = 2.4f;
        _audioSpinRefused = true;
    }

    private static int ComputePegIndex(float wheelAngle, int wedgeCount)
    {
        float wedgeSpan = MathF.Tau / Math.Max(1, wedgeCount);
        return (int)MathF.Floor((wheelAngle + (wedgeSpan * 0.5f)) / wedgeSpan);
    }

    public static float NormalizeAngle(float radians)
    {
        float m = radians % MathF.Tau;
        return m < 0f ? m + MathF.Tau : m;
    }
}
