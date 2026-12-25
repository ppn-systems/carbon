// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Farming;

/// <summary>What a plot's growth needs from outside it: the rules, the rain and the time it is asked about.</summary>
/// <param name="Rules">The rules of the crops.</param>
/// <param name="RainPeriodSeconds">Length of a weather period, or <c>0</c> where it never rains.</param>
/// <param name="RainsIn">Whether it rains in a weather period, or <see langword="null"/> where it never rains.</param>
/// <param name="Now">The time asked about, in UTC unix seconds.</param>
public readonly record struct GrowthConditions(FarmingRules Rules, long RainPeriodSeconds, Func<long, bool>? RainsIn, long Now);
