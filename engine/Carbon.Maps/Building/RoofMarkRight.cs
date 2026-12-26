// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// Who may mark the bare ground of a closed room as open to the sky (ADR-136): the owners of its walls. A wall may be
/// shared with a neighbour, so the actor needs the right over more than half of the walls somebody owns.
/// </summary>
internal sealed class RoofMarkRight
{
    private readonly BuildingGrid _grid;
    private readonly ConstructionLedger _ledger;
    private readonly BuildAuthority _authority;

    public RoofMarkRight(BuildingGrid grid, ConstructionLedger ledger, BuildAuthority authority)
    {
        _grid = grid;
        _ledger = ledger;
        _authority = authority;
    }

    /// <summary>Judges the mark on a tile without a record. Ground that is in no closed room is anybody's.</summary>
    public BuildOutcomeCode Judge(in BuildActor actor, int tileX, int tileY)
    {
        if (_grid.IsRoomBoundaryAt(tileX, tileY))
        {
            return BuildOutcomeCode.Ok;
        }

        Walls walls = new(this, actor);
        return !RoomDetector.IsAreaClosed(tileX, tileY, ref walls) || walls.Owned == 0 || walls.Permitted * 2 > walls.Owned
            ? BuildOutcomeCode.Ok
            : BuildOutcomeCode.PermissionDenied;
    }

    // A wall beside two tiles of the room is counted twice, for the owned and the permitted alike.
    private struct Walls : IAreaBoundary
    {
        private readonly RoofMarkRight _right;
        private readonly BuildActor _actor;

        public Walls(RoofMarkRight right, in BuildActor actor)
        {
            _right = right;
            _actor = actor;
        }

        public int Owned { get; private set; }

        public int Permitted { get; private set; }

        public AreaStep Judge(int fromX, int fromY, int toX, int toY)
        {
            if (!_right._grid.IsRoomBoundaryAt(toX, toY))
            {
                return AreaStep.Open;
            }

            if (_right._ledger.TryGetRecord(toX, toY, out StructureRecord record) && record.OwnerId != 0UL)
            {
                this.Owned++;
                if (_right._authority.Judge(_actor, record.OwnerId, Footprint.Tile(toX, toY)) == BuildOutcomeCode.Ok)
                {
                    this.Permitted++;
                }
            }

            return AreaStep.Closed;
        }
    }
}
