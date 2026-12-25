// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>A kind of particle a biome sheds and how many of it a screen shows on the High preset.</summary>
/// <param name="Kind">The kind.</param>
/// <param name="PerScreen">Particles (sand: streaks) a view of the resting zoom holds.</param>
internal readonly record struct ParticleShed(AmbientParticleKind Kind, int PerScreen);
