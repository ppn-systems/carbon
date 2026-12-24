// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>The hour and weather the wild things over the ground answer to.</summary>
/// <param name="Night">How far into night, 0 to 1.</param>
/// <param name="NightDepth">How dark the night is, 0 to 1.</param>
/// <param name="Rain">How hard it rains, 0 to 1.</param>
/// <param name="BloodMoon">How red the moon is, 0 to 1.</param>
internal readonly record struct WildsSky(float Night, float NightDepth, float Rain, float BloodMoon);
