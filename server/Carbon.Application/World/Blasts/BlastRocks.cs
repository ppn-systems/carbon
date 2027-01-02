// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Caverns;
using Carbon.Application.World.Players;
using Carbon.Application.World.Props;
using Carbon.Items.Definitions;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Caverns.Motherlodes;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Blasts;

/// <summary>
/// What a charge does to stone (ADR-228 D6, D11): the rock, ore, great rocks, stalagmites and cracked walls in reach whose tier it has, each once, the
/// nearest first and at most <see cref="MostRocks"/> of them. A motherlode loses at most half a stage, and only to a
/// owner who is still there to join its crew. Nothing else that stands is touched, and nothing behind a
/// cracked wall that stood when the charge went off (D11). Call under the world lock.
/// </summary>
internal sealed class BlastRocks(
    ChunkWorld2D chunkWorld,
    PropDamage damage,
    PropBreaking breaking,
    PropChangeNotice notice,
    MotherlodeStrikes motherlodes)
{
    public const int MostRocks = 12;

    public void BreakLocked(PlayerState? owner, Vector2 at, ItemChargeConfig charge)
    {
        Span<Rock> found = stackalloc Rock[MostRocks];
        int count = this.Find(owner, at, charge, found);
        for (int i = 0; i < count; i++)
        {
            this.Strike(owner, found[i].X, found[i].Y, charge);
        }
    }

    private static bool IsStone(MapPropKind kind) => kind is
        MapPropKind.Boulder or MapPropKind.BasaltPillar or MapPropKind.StalagmiteSpire or MapPropKind.CopperVein or
        MapPropKind.IronVein or MapPropKind.SilverVein or MapPropKind.GoldVein or MapPropKind.CoalDeposit or
        MapPropKind.CrystalCluster or MapPropKind.GlacialCrystal or MapPropKind.EmberiteVein or MapPropKind.Motherlode or
        MapPropKind.GreatRock or MapPropKind.CrackedWall or MapPropKind.PearlClam or MapPropKind.ResonantVein or
        MapPropKind.SlagheartVein;

    // Keeps the nearest few in order; a motherlode covers the tiles round its own and is as near as the nearest of them.
    private int Find(PlayerState? owner, Vector2 at, ItemChargeConfig charge, Span<Rock> found)
    {
        float size = chunkWorld.TileSize;
        float radius = charge.ReachTiles * size;
        int count = 0;
        int minX = (int)MathF.Floor((at.X - radius) / size) - 1;
        int maxX = (int)MathF.Floor((at.X + radius) / size) + 1;
        int minY = (int)MathF.Floor((at.Y - radius) / size) - 1;
        int maxY = (int)MathF.Floor((at.Y + radius) / size) + 1;
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (!chunkWorld.Props.TryGetPropAt(x, y, out MapProp prop) || prop.Destructibility.IsDestroyed ||
                    !IsStone(prop.Type) || prop.Destructibility.HarvestTier > charge.RockTier ||
                    (prop.Type == MapPropKind.Motherlode && owner is null) ||
                    HiddenChambers.Hides(chunkWorld, x, y))
                {
                    continue;
                }

                Vector2 middle = new((x + 0.5f) * size, (y + 0.5f) * size);
                float spread = prop.Type == MapPropKind.Motherlode ? size : 0f;
                float far = Vector2.DistanceSquared(at, Vector2.Clamp(at, middle - new Vector2(spread), middle + new Vector2(spread)));
                if (far <= radius * radius)
                {
                    count = Insert(found, count, new Rock(x, y, far));
                }
            }
        }

        return count;
    }

    private static int Insert(Span<Rock> found, int count, Rock rock)
    {
        int place = count;
        while (place > 0 && found[place - 1].Far > rock.Far)
        {
            place--;
        }

        if (place == found.Length)
        {
            return count;
        }

        int kept = Math.Min(count, found.Length - 1);
        found[place..kept].CopyTo(found[(place + 1)..]);
        found[place] = rock;
        return kept + 1;
    }

    private void Strike(PlayerState? owner, int x, int y, ItemChargeConfig charge)
    {
        if (!chunkWorld.Props.TryGetPropAt(x, y, out MapProp before))
        {
            return;
        }

        bool lode = before.Type == MapPropKind.Motherlode;
        float blow = lode
            ? Math.Min(charge.RockDamage, before.Destructibility.MaxDurability / (MotherlodeStages.Count * 2))
            : charge.RockDamage;
        if (!damage.TryDamage(x, y, before.Type, blow, charge.RockTier, out MapProp after))
        {
            return;
        }

        if (lode)
        {
            motherlodes.Struck(owner!, x, y, in before, in after);
        }
        else if (after.Destructibility.IsDestroyed)
        {
            after = breaking.Broke(owner, x, y, in before, in after);
        }

        notice.Tell(x, y, after.Destructibility.CurrentDurability, after.Destructibility.IsDestroyed, after.GrowthStage);
    }

    private readonly record struct Rock(int X, int Y, float Far);
}
