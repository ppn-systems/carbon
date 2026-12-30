// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Rendering.Effects.Moments;

/// <summary>
/// Watches the realm of the hero and of every visible player, and keeps the breakthroughs in play, at most
/// <see cref="Capacity"/> at once. It follows each player where they walk and forgets those no longer seen.
/// </summary>
internal sealed class BreakthroughWatch
{
    /// <summary>Most breakthroughs played at once.</summary>
    public const int Capacity = 4;

    /// <summary>The hero's key: no replicated entity has the network id 0.</summary>
    public const ulong Hero = 0UL;

    private readonly Dictionary<ulong, (byte Tier, int Seen)> _realms = new(64);
    private readonly Play[] _plays = new Play[Capacity];
    private int _count;
    private int _frame;

    private struct Play
    {
        public ulong Id;
        public float Age;
        public Vector2 Position;
        public ColorRgba Accent;
    }

    /// <summary>Gets how many breakthroughs are in play.</summary>
    public int Count => _count;

    /// <summary>Gets the breakthrough at <paramref name="index"/>: its age, its place and the colour of its realm.</summary>
    public (float Age, Vector2 Position, ColorRgba Accent) this[int index] =>
        (_plays[index].Age, _plays[index].Position, _plays[index].Accent);

    /// <summary>Forgets every realm and breakthrough (the world was left).</summary>
    public void Reset()
    {
        _realms.Clear();
        _count = 0;
    }

    /// <summary>Starts a frame: ages the breakthroughs in play and drops those that are over.</summary>
    public void Age(float frameDt)
    {
        _frame++;
        for (int i = _count - 1; i >= 0; i--)
        {
            _plays[i].Age += MathF.Max(0f, frameDt);
            if (_plays[i].Age >= BreakthroughMoment.Seconds)
            {
                _plays[i] = _plays[--_count];
            }
        }
    }

    /// <summary>Records one player in sight this frame and starts a breakthrough when their realm rose.</summary>
    public void See(ulong id, ulong power, Vector2 position, PowerRealmConfig realms)
    {
        ArgumentNullException.ThrowIfNull(realms);
        byte tier = realms.ResolveTier(power);
        _ = _realms.TryGetValue(id, out (byte Tier, int Seen) seen);
        _realms[id] = (tier, _frame);
        for (int i = 0; i < _count; i++)
        {
            if (_plays[i].Id == id)
            {
                _plays[i].Position = position;
            }
        }

        if (RealmRise.Is(seen.Tier, tier))
        {
            this.Start(id, position, PowerRealmPalette.Accent(tier));
        }
    }

    /// <summary>Ends a frame: forgets the players not seen in it, and their breakthroughs.</summary>
    public void Forget()
    {
        // Removing while enumerating is allowed for a Dictionary and allocates nothing.
        foreach (KeyValuePair<ulong, (byte Tier, int Seen)> entry in _realms)
        {
            if (entry.Value.Seen != _frame)
            {
                _ = _realms.Remove(entry.Key);
                this.Stop(entry.Key);
            }
        }
    }

    // A player who rises again starts over; past the limit the oldest breakthrough gives way.
    private void Start(ulong id, Vector2 position, ColorRgba accent)
    {
        this.Stop(id);
        int slot = _count;
        if (_count == Capacity)
        {
            slot = 0;
            for (int i = 1; i < Capacity; i++)
            {
                if (_plays[i].Age > _plays[slot].Age)
                {
                    slot = i;
                }
            }
        }
        else
        {
            _count++;
        }

        _plays[slot] = new Play { Id = id, Position = position, Accent = accent };
    }

    private void Stop(ulong id)
    {
        for (int i = _count - 1; i >= 0; i--)
        {
            if (_plays[i].Id == id)
            {
                _plays[i] = _plays[--_count];
            }
        }
    }
}
