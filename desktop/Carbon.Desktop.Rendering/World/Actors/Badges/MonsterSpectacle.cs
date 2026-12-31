// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors.Badges;

/// <summary>
/// What the monsters in view are doing beyond standing, walking and striking: arriving, and a boss passing into its next
/// phase. Collected once a frame; the presenters ask it how a figure stands and have it draw the squares around it.
/// </summary>
internal sealed class MonsterSpectacle(IVectorArtLibrary? art)
{
    private readonly ArrivalPresenter _arrivals = new(art);
    private readonly BossPhasePresenter _phases = new(art);
    private readonly SpectacleCells _cells = new();

    /// <summary>Gets how many squares this frame holds.</summary>
    public int CellsDrawn => _cells.Count;

    /// <summary>Takes this frame's arrivals and phases.</summary>
    public void Collect(IWorldReadModel world, IReadOnlyList<RemoteEntityView> remotes, ImpactPresenter impact, ImpactFeelOptions feel, bool low, float dt)
    {
        _cells.Begin();
        _phases.Collect(world, remotes, impact, feel, low, dt, _cells);
        _arrivals.Collect(world, remotes, impact, feel, low, _cells);
    }

    /// <summary>Gets the figure of <paramref name="networkId"/> while it arrives or rears.</summary>
    public bool TryGet(ulong networkId, out ArrivalFigure figure) =>
        _arrivals.TryGet(networkId, out figure) || _phases.TryGet(networkId, out figure);

    /// <summary>Draws every square that lies on the ground.</summary>
    public void DrawGround(GeometryBatch batch) => _cells.DrawGround(batch);

    /// <summary>Draws the squares of one monster behind or in front of its figure.</summary>
    public void Draw(GeometryBatch batch, ulong networkId, ArrivalLayer layer) => _cells.Draw(batch, networkId, layer);
}
