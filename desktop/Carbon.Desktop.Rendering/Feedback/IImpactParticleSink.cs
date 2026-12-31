// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.VectorArt.Animation.Poses;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>Receives impact particle bursts from <see cref="ImpactPresenter"/>.</summary>
public interface IImpactParticleSink
{
    /// <summary>Spawns a burst at <paramref name="position"/>, thrown along <paramref name="direction"/>.</summary>
    /// <param name="position">Impact position.</param>
    /// <param name="direction">Swing direction.</param>
    /// <param name="material">What was hit.</param>
    /// <param name="intensity">Burst size multiplier (1 = normal).</param>
    /// <param name="reducedFlashes">Whether the bright glints of a burst are left out (<c>reduce_flashes</c>).</param>
    void SpawnStrikeBurst(Vector2 position, Vector2 direction, ImpactMaterial material, float intensity, bool reducedFlashes = false);
}
