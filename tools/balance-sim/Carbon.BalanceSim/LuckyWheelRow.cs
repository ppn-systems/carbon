// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>One spin of the lucky wheel for the stages of one gold band.</summary>
/// <param name="MinLevel">First stage of the band.</param>
/// <param name="MaxLevel">Last stage of the band.</param>
/// <param name="ExpectedValue">Mean gold and sale value of its prize.</param>
/// <param name="Stake">Bounty gold given up for its tickets.</param>
internal sealed record LuckyWheelRow(int MinLevel, int MaxLevel, double ExpectedValue, double Stake);
