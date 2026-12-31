// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Configuration.Profiles;

/// <summary>A weather that has been, so that a capture can show the time after a rain.</summary>
/// <param name="RainSeconds">How long it rained.</param>
/// <param name="SinceSeconds">How long ago that rain ended.</param>
public readonly record struct WeatherPast(float RainSeconds, float SinceSeconds);
