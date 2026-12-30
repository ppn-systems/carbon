// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Building.C2S;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Desktop.Networking.Player.Combat;
using Carbon.Items.Catalog;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Networking.World.Building;

/// <summary>
/// Sends the requests of building (ADR-045), holding back what the client can see would be refused and saying why where
/// the server would not. Nothing here changes the world.
/// </summary>
internal sealed class BuildingRequests(
    ReplicatedWorld world,
    PlacementChecks rules,
    PacketOutbox outbox,
    GameplayCommandSender commands,
    OwnActs acts,
    SessionFeedback feedback,
    BuildPermissionRequest permission) : IBuildingRequests
{
    private readonly ReplicatedWorld _world = world ?? throw new ArgumentNullException(nameof(world));
    private readonly PlacementChecks _rules = rules ?? throw new ArgumentNullException(nameof(rules));
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly GameplayCommandSender _commands = commands ?? throw new ArgumentNullException(nameof(commands));
    private readonly OwnActs _acts = acts ?? throw new ArgumentNullException(nameof(acts));
    private readonly SessionFeedback _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
    private readonly BuildPermissionRequest _permission = permission ?? throw new ArgumentNullException(nameof(permission));

    /// <inheritdoc/>
    public bool TryDemolishStructure(Vector2 aimWorldPosition)
    {
        if (!_outbox.CanSend || _world.ChunkWorld is not { } world)
        {
            return false;
        }

        int tx = (int)MathF.Floor(aimWorldPosition.X / world.TileSize);
        int ty = (int)MathF.Floor(aimWorldPosition.Y / world.TileSize);
        bool hasStructure = world.Buildings.TryGetStructure(tx, ty, out StructureTile existing) && existing.Type != StructureKind.None;

        // A blueprint / frame (synced through chunk deltas) is cancelled by the same request.
        if (!hasStructure && !world.SiteBook.IsReserved(tx, ty))
        {
            return false;
        }

        _acts.BeginAtTile(PlayerAct.Fell, tx, ty);
        _ = _commands.SendStructureDemolishAsync(tx, ty);
        return true;
    }

    /// <inheritdoc/>
    public bool TryPlaceStructure(int tileX, int tileY, StructureKind structureType, StructureRotation rotation = StructureRotation.North)
    {
        if (!this.MayAsk([(tileX, tileY)], structureType))
        {
            return false;
        }

        _acts.BeginAtTile(ItemActRules.OfStructure(structureType), tileX, tileY);
        _ = _commands.SendStructurePlaceAsync(tileX, tileY, structureType, rotation);
        return true;
    }

    /// <inheritdoc/>
    public bool TryPlaceStructureBatch(ReadOnlySpan<(int X, int Y)> tiles, StructureKind structureType, StructureRotation rotation = StructureRotation.North)
    {
        if (tiles.IsEmpty || tiles.Length > PlaceStructureBatch.MaxTiles || !this.MayAsk(tiles, structureType))
        {
            return false;
        }

        StructureTileWire[] sent = new StructureTileWire[tiles.Length];
        for (int i = 0; i < tiles.Length; i++)
        {
            sent[i] = new StructureTileWire { TileX = tiles[i].X, TileY = tiles[i].Y };
        }

        _acts.BeginAtTile(ItemActRules.OfStructure(structureType), sent[0].TileX, sent[0].TileY);
        _ = _commands.SendStructurePlaceBatchAsync(sent, structureType, rotation);
        return true;
    }

    /// <inheritdoc/>
    public bool TryToggleDoor(int tileX, int tileY)
    {
        if (!_outbox.CanSend ||
            !_world.ChunkWorld!.Buildings.TryGetStructure(tileX, tileY, out StructureTile st) || st.Category != StructureCategory.Door)
        {
            return false;
        }

        _acts.BeginAtTile(PlayerAct.Reach, tileX, tileY);
        _ = _commands.SendDoorToggleAsync(tileX, tileY);
        return true;
    }

    /// <inheritdoc/>
    public bool TryRepairStructure(int tileX, int tileY)
    {
        if (!this.MayWorkOn(tileX, tileY))
        {
            return false;
        }

        _acts.BeginAtTile(PlayerAct.Hammer, tileX, tileY, mends: true);
        _ = _commands.SendStructureRepairAsync(tileX, tileY);
        return true;
    }

    /// <inheritdoc/>
    public bool TryUninstallStructure(int tileX, int tileY)
    {
        if (!this.MayWorkOn(tileX, tileY))
        {
            return false;
        }

        _acts.BeginAtTile(PlayerAct.Fell, tileX, tileY);
        _ = _commands.SendStructureUninstallAsync(tileX, tileY);
        return true;
    }

    /// <inheritdoc/>
    public bool TryToggleNoRoof(int tileX, int tileY, bool noRoof)
    {
        if (!_outbox.CanSend || _world.ChunkWorld is null)
        {
            return false;
        }

        _ = _commands.SendRoofToggleAsync(tileX, tileY, noRoof);
        return true;
    }

    /// <inheritdoc/>
    public bool TryUpdateBuildPermission(string targetCharacterName, bool allow)
    {
        if (!_outbox.CanSend || string.IsNullOrWhiteSpace(targetCharacterName))
        {
            return false;
        }

        _ = _permission.SendAsync(_outbox.Current!, targetCharacterName, allow);
        return true;
    }

    // A structure stands on the tile to be repaired or taken out.
    private bool MayWorkOn(int tileX, int tileY) =>
        _outbox.CanSend && _world.ChunkWorld is not null &&
        _world.ChunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile st) && st.IsOccupied;

    // The checks of one order and of a drag, in their order. ADR-102 D7: the server refuses to build around the boss's
    // spot without a word, so the reason is said here; a drag that is only partly inside still goes out.
    private bool MayAsk(ReadOnlySpan<(int X, int Y)> tiles, StructureKind type)
    {
        if (!_outbox.CanSend || type == StructureKind.None || !_rules.TryDefine(type, out StructureDefinition piece))
        {
            return false;
        }

        if (!_rules.HasTool(piece) && !_rules.TakesUpByHand(tiles, piece))
        {
            _feedback.Notify(HudNotice.Warning(GameText.Get("refusal.place.no_tool")));
            return false;
        }

        int inside = _rules.CountOnBossGround(tiles);
        if (inside > 0)
        {
            _feedback.Notify(HudNotice.Info(GameText.Get("world_boss.no_building")));
        }

        return inside != tiles.Length;
    }
}
