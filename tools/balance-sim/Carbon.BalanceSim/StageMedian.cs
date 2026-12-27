// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.BalanceSim;

/// <summary>A stage over the runs of the judged keys.</summary>
/// <param name="Level">Equivalent monster stage.</param>
/// <param name="Hours">Median hours spent at it.</param>
/// <param name="VeinShare">Median share of them at veins.</param>
internal sealed record StageMedian(int Level, double Hours, double VeinShare);
