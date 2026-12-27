// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Sockets;

namespace Carbon.Progression.Rewards;

/// <summary>
/// What the gear of one player adds to what their own kills pay (ADR-198): power, potential and gold, each by its own
/// percent and none with a cap. The part of a point a kill leaves over is carried to the next one, so nothing is lost and
/// nothing is rounded up. A mutable value: copy it to try an amount and keep the copy when the amount is paid.
/// </summary>
public struct KillGains
{
    // Carries are kept in hundredths of a percent, so a percent with two decimals adds up exactly.
    private const uint Whole = 10_000U;

    private uint _powerRate;
    private uint _potentialRate;
    private uint _goldRate;
    private uint _powerCarry;
    private uint _potentialCarry;
    private uint _goldCarry;

    /// <summary>Gets the percent added to power from kills.</summary>
    public readonly float PowerPercent => _powerRate / 100f;

    /// <summary>Gets the percent added to potential from kills.</summary>
    public readonly float PotentialPercent => _potentialRate / 100f;

    /// <summary>Gets the percent added to gold from kills.</summary>
    public readonly float GoldPercent => _goldRate / 100f;

    /// <summary>Gets a value indicating whether the gear adds nothing.</summary>
    public readonly bool IsEmpty => (_powerRate | _potentialRate | _goldRate) == 0U;

    /// <summary>Takes the sums of the gear; the carries stay.</summary>
    /// <param name="gems">Summed gem values.</param>
    public void Follow(in GemBonus gems)
    {
        _powerRate = Rate(gems[GemStat.PowerGainPercent]);
        _potentialRate = Rate(gems[GemStat.PotentialGainPercent]);
        _goldRate = Rate(gems[GemStat.GoldGainPercent]);
    }

    /// <summary>Gets the power <paramref name="amount"/> pays with the gear.</summary>
    /// <param name="amount">What the kill pays without it.</param>
    public ulong Power(ulong amount) => Raise(amount, _powerRate, ref _powerCarry);

    /// <summary>Gets the potential <paramref name="amount"/> pays with the gear.</summary>
    /// <param name="amount">What the kill pays without it.</param>
    public ulong Potential(ulong amount) => Raise(amount, _potentialRate, ref _potentialCarry);

    /// <summary>Gets the gold <paramref name="amount"/> gives with the gear.</summary>
    /// <param name="amount">What the pile holds for this player.</param>
    public long Gold(long amount) =>
        amount <= 0L ? amount : (long)Math.Min(long.MaxValue, Raise((ulong)amount, _goldRate, ref _goldCarry));

    private static uint Rate(float percent) => percent > 0f ? (uint)MathF.Round(percent * 100f) : 0U;

    private static ulong Raise(ulong amount, uint rate, ref uint carry)
    {
        if (rate == 0U)
        {
            return amount;
        }

        UInt128 parts = ((UInt128)amount * rate) + carry;
        carry = (uint)(parts % Whole);
        UInt128 raised = amount + (parts / Whole);
        return raised > ulong.MaxValue ? ulong.MaxValue : (ulong)raised;
    }
}
