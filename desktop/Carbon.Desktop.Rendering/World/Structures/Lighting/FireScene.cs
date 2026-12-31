// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Common.LightingAndWeather;

namespace Carbon.Desktop.Rendering.World.Structures.Lighting;

/// <summary>What the fires of one frame are drawn under.</summary>
/// <param name="Time">Animation time in seconds.</param>
/// <param name="Cell">The edge of one cell.</param>
/// <param name="Rain">Rain intensity, 0..1.</param>
/// <param name="Rich">Smoke and embers rise (not on Low and not with reduced motion).</param>
/// <param name="Still">Flames and rings show their first picture.</param>
/// <param name="SteadyLight">The lights do not flicker (<c>reduce_flashes</c>).</param>
/// <param name="CollectLights">It is dark enough for lights to show.</param>
/// <param name="Wind">The wind of the frame.</param>
internal readonly record struct FireScene(float Time, float Cell, float Rain, bool Rich, bool Still, bool SteadyLight, bool CollectLights, WindField Wind);
