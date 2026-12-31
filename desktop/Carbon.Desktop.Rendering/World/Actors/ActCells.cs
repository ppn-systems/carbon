// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// What flies at an act's contact: a splinter of light under the hammer, chips, clods, seeds and drops, as square cells
/// from a fixed pool. At most <see cref="MostPerAct"/> per act; nothing allocates.
/// </summary>
internal sealed class ActCells
{
    /// <summary>The most cells one act raises.</summary>
    public const int MostPerAct = 40;

    private const int Capacity = 384;
    private const float CellUnits = 1.5f;

    private static readonly ColorRgba s_splinter = new(255, 236, 170, 255);
    private static readonly ColorRgba s_water = new(120, 196, 255, 255);
    private static readonly ColorRgba s_foam = new(206, 236, 255, 255);
    private static readonly ColorRgba s_seed = new(242, 208, 107, 255);
    private static readonly ColorRgba s_leaf = new(92, 184, 104, 255);

    private readonly Cell[] _cells = new Cell[Capacity];
    private int _count;
    private int _next;
    private uint _seed = 0x9E3779B9u;

    /// <summary>Gets how many cells are alive, the waiting ones included.</summary>
    public int Count => _count;

    /// <summary>Raises the cells of <paramref name="act"/>.</summary>
    /// <param name="act">The act at its contact.</param>
    /// <param name="foot">The actor's feet.</param>
    /// <param name="toward">The unit way the actor faces.</param>
    /// <param name="hit">The colour of what is hit.</param>
    /// <param name="shade">Its darker colour.</param>
    public void Burst(PlayerAct act, Vector2 foot, Vector2 toward, ColorRgba hit, ColorRgba shade)
    {
        // Facing north the work is behind the figure on screen: it is shown beside it, where the tool is, not on its back.
        Vector2 aside = toward.Y < -0.7f ? new Vector2(12f, 0f) : Vector2.Zero;
        Vector2 ground = foot + (toward * 15f) + aside;
        Vector2 work = foot + (toward * 14f) + aside + new Vector2(0f, -8f);
        switch (act)
        {
            case PlayerAct.Hammer:
                this.Spray(work, 6, s_splinter, s_splinter, 46f, 30f, 0.18f, 60f, 0f, 1);
                this.Spray(work, 8, hit, shade, 30f, 26f, 0.34f, 150f, ground.Y, 1);
                break;
            case PlayerAct.Fell:
                this.Spray(work, 18, hit, shade, 40f, 34f, 0.42f, 170f, ground.Y, 2);
                break;
            case PlayerAct.Till:
                this.Spray(ground, 18, hit, shade, 26f, 40f, 0.40f, 190f, ground.Y + 2f, 2);
                break;
            case PlayerAct.Dig:
                this.Spray(ground, 16, hit, shade, 24f, 46f, 0.46f, 190f, ground.Y + 2f, 2);
                break;
            case PlayerAct.Sow:
                this.Cast(foot + new Vector2(0f, -12f), toward, 20);
                break;
            case PlayerAct.Pour:
                this.Pour(foot + (toward * 17f) + new Vector2(0f, -10f), toward, ground.Y);
                break;
            case PlayerAct.Pluck:
                this.Spray(ground, 4, s_leaf, s_leaf, 8f, 42f, 0.30f, 90f, 0f, 1);
                break;
            case PlayerAct.None or PlayerAct.Swing or PlayerAct.Eat or PlayerAct.Drink or PlayerAct.Reach
                or PlayerAct.Kneel or _:
                break;
        }
    }

    /// <summary>Advances the cells by the frame's time.</summary>
    public void Update(float dt)
    {
        if (dt <= 0f)
        {
            return;
        }

        for (int i = _count - 1; i >= 0; i--)
        {
            ref Cell cell = ref _cells[i];
            if (cell.Wait > 0f)
            {
                cell.Wait -= dt;
                continue;
            }

            cell.Life -= dt;
            if (cell.Life <= 0f)
            {
                _cells[i] = _cells[--_count];
                continue;
            }

            cell.Velocity.Y += cell.Fall * dt;
            cell.Position += cell.Velocity * dt;

            // What comes down lies where it landed until it is gone.
            if (cell.Ground > 0f && cell.Velocity.Y > 0f && cell.Position.Y >= cell.Ground)
            {
                cell.Position.Y = cell.Ground;
                cell.Velocity = Vector2.Zero;
                cell.Fall = 0f;
            }
        }
    }

    /// <summary>Draws the cells that are under way, but none under a roof that shows.</summary>
    public void Draw(GeometryBatch batch, RoofCover? cover = null)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float pixel = WildPixels.Of(batch);
        for (int i = 0; i < _count; i++)
        {
            ref readonly Cell cell = ref _cells[i];
            if (cell.Wait > 0f || cover?.Hides(cell.Position) == true)
            {
                continue;
            }

            float size = WildPixels.Length(cell.Size * CellUnits, pixel);
            WildPixels.Box(batch, cell.Position, size, size, cell.Color.WithAlpha(cell.Life < 0.1f ? (byte)140 : (byte)255), pixel);
        }
    }

    private void Spray(Vector2 at, int count, ColorRgba hit, ColorRgba shade, float out_, float up, float life, float fall, float ground, int size)
    {
        for (int i = 0; i < count; i++)
        {
            this.Add(new Cell
            {
                Position = at + new Vector2(this.Signed() * 2f, this.Signed()),
                Velocity = new Vector2(this.Signed() * out_, -(0.35f + this.Unit()) * up),
                Life = life * (0.7f + (0.6f * this.Unit())),
                Fall = fall,
                Ground = ground > 0f ? ground + (this.Signed() * 3f) : 0f,
                Size = i % 3 == 0 ? size : 1,
                Color = (i & 1) == 0 ? hit : shade,
            });
        }
    }

    // Seeds leave the hand in a half circle, one after another.
    private void Cast(Vector2 from, Vector2 toward, int count)
    {
        float heading = MathF.Atan2(toward.Y, toward.X);
        for (int i = 0; i < count; i++)
        {
            float angle = heading + (((i / (float)(count - 1)) - 0.5f) * 2.4f);
            (float sin, float cos) = MathF.SinCos(angle);
            float speed = 34f + (this.Unit() * 14f);
            this.Add(new Cell
            {
                Position = from,
                Velocity = new Vector2(cos * speed, (sin * speed * 0.5f) - 26f),
                Wait = i * 0.006f,
                Life = 0.6f,
                Fall = 120f,
                Ground = from.Y + 12f + (sin * 8f),
                Size = 1,
                Color = s_seed,
            });
        }
    }

    // Water leaves the spout for as long as the can is tipped.
    private void Pour(Vector2 spout, Vector2 toward, float ground)
    {
        for (int i = 0; i < MostPerAct; i++)
        {
            this.Add(new Cell
            {
                Position = spout + new Vector2(this.Signed() * 1.5f, this.Signed()),
                Velocity = new Vector2((toward.X * 16f) + (this.Signed() * 5f), (toward.Y * 8f) + 6f),
                Wait = i * (0.45f / MostPerAct),
                Life = 0.34f,
                Fall = 170f,
                Ground = ground + (this.Signed() * 3f),
                Size = i % 4 == 0 ? 2 : 1,
                Color = i % 4 == 0 ? s_foam : s_water,
            });
        }
    }

    private void Add(in Cell cell)
    {
        if (_count < Capacity)
        {
            _cells[_count++] = cell;
            return;
        }

        _next = (_next + 1) % Capacity;
        _cells[_next] = cell;
    }

    private float Unit()
    {
        unchecked
        {
            _seed = (_seed * 1664525u) + 1013904223u;
            return (_seed >> 16) / 65535f;
        }
    }

    private float Signed() => (this.Unit() * 2f) - 1f;

    private struct Cell
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float Wait;
        public float Life;
        public float Fall;
        public float Ground;
        public int Size;
        public ColorRgba Color;
    }
}
