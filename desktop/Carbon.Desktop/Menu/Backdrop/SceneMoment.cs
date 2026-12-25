// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>What the moving parts are drawn from.</summary>
/// <param name="Time">Seconds the scene has run; a still picture keeps it fixed.</param>
/// <param name="Dusk">1 when the scene begins, 0 once it is night.</param>
/// <param name="SteadyLight">Whether the light of the fire holds still (Reduce Flashes, a still picture).</param>
internal readonly record struct SceneMoment(float Time, float Dusk, bool SteadyLight);
