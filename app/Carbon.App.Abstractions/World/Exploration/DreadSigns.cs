// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;

namespace Carbon.App.Abstractions.World.Exploration;

/// <summary>
/// Picks the signs of the underworld and lets them run (prompt 477): calm, a sign, silence, then mostly nothing; now and
/// then something answers it. The gaps are long, uneven and shorter as the dread is higher, no sign comes twice in a row
/// and none begins in a fight. Its chances are its own: nothing of the world or its seed is read. Allocation-free.
/// </summary>
public sealed class DreadSigns
{
    /// <summary>The least seconds between two signs at the highest dread.</summary>
    public const float ShortestGap = 40f;

    /// <summary>The least seconds between two signs at the lowest dread.</summary>
    public const float LongestGap = 240f;

    /// <summary>A gap is its least length and up to this share of it more, drawn anew each time.</summary>
    public const float GapSpread = 0.9f;

    /// <summary>The seconds of held breath after a sign.</summary>
    public const float SilenceSeconds = 3.5f;

    /// <summary>The seconds the shape is there.</summary>
    public const float ShapeSeconds = 4.2f;

    /// <summary>The share of signs that something answers.</summary>
    public const float AnswerChance = 0.18f;

    // Signs that must have passed before everything stops again, and the chance of it then.
    private const int HushRest = 7;
    private const float HushChance = 0.2f;

    // After a fight no sign begins at once.
    private const float AfterFight = 12f;

    // What of the floor a screen shows about the hero, in tiles: a seen sign stands inside it or does not begin.
    private const float SeenAcross = 7.5f;
    private const float SeenUp = 4f;

    // Tiles the eyes let one come before they close.
    private const float EyesBear = 0.75f;
    private const float EyesClosing = 0.25f;

    private uint _chance;
    private float _waited;
    private float _spread;
    private float _silence;
    private float _walked;
    private float _stood;
    private uint _number;
    private int _sinceHush;
    private SignKind _last;
    private float _eyesDistance;
    private bool _answerDue;
    private bool _answering;

    /// <summary>Initializes a new instance of the <see cref="DreadSigns"/> class.</summary>
    /// <param name="chance">Starts the chances; never the seed of a world.</param>
    public DreadSigns(uint chance)
    {
        _chance = chance | 1u;
        _spread = this.Next();
    }

    /// <summary>Gets the sign that runs.</summary>
    public Sign Current { get; private set; }

    /// <summary>Gets whether the held breath after a sign is on.</summary>
    public bool Silent => _silence > 0f;

    /// <summary>Gets the least seconds from one sign to the next at this dread.</summary>
    public static float GapAt(float level) => float.Lerp(LongestGap, ShortestGap, Math.Clamp(level, 0f, 1f));

    /// <summary>Forgets the sign that runs and begins the calm anew (another world, a death).</summary>
    public void Reset()
    {
        this.Current = default;
        _silence = 0f;
        _waited = 0f;
        _walked = 0f;
        _stood = 0f;
        _answerDue = false;
        _answering = false;
        _last = SignKind.None;
    }

    /// <summary>Lets <paramref name="seconds"/> pass.</summary>
    public void Advance(in SignSurroundings around, float level, IDreadGround ground, float seconds)
    {
        ArgumentNullException.ThrowIfNull(ground);
        bool stopped = this.Follow(around.Walking, seconds);
        if (around.InFight)
        {
            this.Current = default;
            _silence = 0f;
            _answerDue = false;
            _answering = false;
            _waited = Math.Min(_waited, Math.Max(0f, this.Wait(level) - AfterFight));
            return;
        }

        if (this.Current.Kind != SignKind.None)
        {
            this.Run(in around, ground, seconds);
            return;
        }

        if (_silence > 0f)
        {
            _silence = Math.Max(0f, _silence - seconds);
            if (_silence <= 0f && _answerDue)
            {
                _answerDue = false;
                this.Answer(in around, ground);
            }

            return;
        }

        _waited += seconds;
        if (_waited >= this.Wait(level))
        {
            this.Begin(in around, ground, stopped);
        }
    }

    private float Wait(float level) => GapAt(level) * (1f + (GapSpread * _spread));

    // Whether the hero has just stopped after walking for a while.
    private bool Follow(bool walking, float seconds)
    {
        if (walking)
        {
            _walked = _stood > 0f ? seconds : _walked + seconds;
            _stood = 0f;
            return false;
        }

        _stood += seconds;
        return _walked >= 1.2f && _stood is >= 0.2f and < 0.8f;
    }

    private void Run(in SignSurroundings around, IDreadGround ground, float seconds)
    {
        Sign sign = this.Current with { Age = this.Current.Age + seconds };

        // A sign that is seen gives way to a monster's warning.
        if (IsCovering(in sign, ground, around.TileSize))
        {
            this.End();
            return;
        }

        if (sign.Kind == SignKind.Eyes)
        {
            float tiles = Vector2.Distance(around.Hero, sign.Place);

            // Light, somebody on their tile: gone at once. Somebody coming nearer: they close.
            if (tiles <= around.LightRadius || !IsClearAt(ground, sign.Place, around.TileSize))
            {
                this.End();
                return;
            }

            if (tiles < _eyesDistance - (EyesBear * around.TileSize) && sign.Age < sign.Seconds - EyesClosing)
            {
                sign = sign with { Seconds = sign.Age + EyesClosing };
            }
        }

        if (sign.Age >= sign.Seconds)
        {
            this.End();
            return;
        }

        this.Current = sign;
    }

    private void End()
    {
        this.Current = default;
        _silence = SilenceSeconds;
        _answerDue = !_answering && _last != SignKind.Hush && this.Next() < AnswerChance;
        _answering = false;

        // The next calm is counted from here.
        _waited = 0f;
        _spread = this.Next();
    }

    private void Begin(in SignSurroundings around, IDreadGround ground, bool stopped)
    {
        _sinceHush++;
        if (_sinceHush > HushRest && this.Next() < HushChance && this.Start(SignKind.Hush, in around, ground))
        {
            _sinceHush = 0;
            return;
        }

        if (stopped && _last != SignKind.Steps && this.Next() < 0.6f && this.Start(SignKind.Steps, in around, ground))
        {
            return;
        }

        SignKind own = OwnOf(around.Region);
        if (own != SignKind.None && own != _last && this.Next() < 0.3f && this.Start(own, in around, ground))
        {
            return;
        }

        // The rest, from a place drawn by chance and on to the next until one finds room.
        ReadOnlySpan<SignKind> any =
        [
            SignKind.Stone, SignKind.Drag, SignKind.Breath, SignKind.Knock, SignKind.Whisper,
            SignKind.Eyes, SignKind.Shape, SignKind.LanternSinks,
        ];
        int first = (int)(this.Next() * any.Length) % any.Length;
        for (int i = 0; i < any.Length; i++)
        {
            SignKind kind = any[(first + i) % any.Length];
            if (kind != _last && this.Start(kind, in around, ground))
            {
                return;
            }
        }
    }

    // What answers a sign is seen, from about where the sign was: eyes, or something that passes.
    private void Answer(in SignSurroundings around, IDreadGround ground)
    {
        SignKind first = this.Next() < 0.5f ? SignKind.Eyes : SignKind.Shape;
        SignKind other = first == SignKind.Eyes ? SignKind.Shape : SignKind.Eyes;
        _answering = true;
        if ((first == _last || !this.Start(first, in around, ground)) && (other == _last || !this.Start(other, in around, ground)))
        {
            _answering = false;
        }
    }

    private static SignKind OwnOf(BiomeKind region) =>
        region == BiomeKind.GlowcapForest ? SignKind.GlowcapsDark
        : region == BiomeKind.SunlessShore ? SignKind.Ripple
        : region == BiomeKind.CrystalForest ? SignKind.LateReflection
        : region == BiomeKind.SeaOfFire ? SignKind.Groan
        : SignKind.None;

    private bool Start(SignKind kind, in SignSurroundings around, IDreadGround ground)
    {
        Vector2 place = around.Hero;
        Vector2 toward = Vector2.Zero;
        float tile = around.TileSize;
        float edge = Math.Max(around.LightRadius + (2f * tile), 6.5f * tile);
        float seconds;
        switch (kind)
        {
            case SignKind.Steps:
            case SignKind.Stone:
                Vector2 behind = around.Facing == Vector2.Zero ? this.AnyWay() : -around.Facing;
                place += behind * tile * (11f + (3f * this.Next()));
                seconds = 2f;
                break;
            case SignKind.Drag:
            case SignKind.Breath:
            case SignKind.Knock:
            case SignKind.Whisper:
            case SignKind.Groan:
                place += this.AnyWay() * tile * ((kind == SignKind.Breath ? 9f : 13f) + (5f * this.Next()));
                seconds = 2.8f;
                break;
            case SignKind.Hush:
                seconds = 6f + (3f * this.Next());
                break;
            case SignKind.LanternSinks:
                seconds = 1.8f;
                break;
            case SignKind.Eyes:
                if (!this.TryRing(in around, ground, edge, Floor.Open, out place))
                {
                    return false;
                }

                _eyesDistance = Vector2.Distance(around.Hero, place);
                seconds = 6f + (4f * this.Next());
                break;
            case SignKind.Shape:
                if (!this.TryRing(in around, ground, edge, Floor.Beside, out place))
                {
                    return false;
                }

                // It comes out of the rock beside it and goes back there: it stands in the middle of its tile.
                place = new Vector2((MathF.Floor(place.X / tile) + 0.5f) * tile, (MathF.Floor(place.Y / tile) + 0.5f) * tile);
                toward = ground.IsRock((int)MathF.Floor(place.X / tile) + 1, (int)MathF.Floor(place.Y / tile)) ? Vector2.UnitX : -Vector2.UnitX;
                seconds = ShapeSeconds;
                break;
            case SignKind.GlowcapsDark:
                if (!this.TryRing(in around, ground, edge, Floor.Open, out Vector2 middle))
                {
                    return false;
                }

                Vector2 outward = Vector2.Normalize(middle - around.Hero);
                toward = new Vector2(-outward.Y, outward.X) * (this.Next() < 0.5f ? 1f : -1f);
                place = middle - (toward * tile * 5f);
                seconds = 4.5f;
                break;
            case SignKind.Ripple:
                if (!this.TryRing(in around, ground, tile * (5f + (4f * this.Next())), Floor.Water, out place))
                {
                    return false;
                }

                seconds = 3.2f;
                break;
            case SignKind.LateReflection:
                if (!this.TryRing(in around, ground, tile * 3f, Floor.Crystal, out place) &&
                    !this.TryRing(in around, ground, tile * 5f, Floor.Crystal, out place))
                {
                    return false;
                }

                seconds = 5f;
                break;
            case SignKind.None:
            default:
                return false;
        }

        _last = kind;
        _number++;
        this.Current = new Sign(kind, place, toward, 0f, seconds, _number);
        return true;
    }

    private enum Floor : byte
    {
        Open,
        Water,
        Crystal,
        Beside,
    }

    // A tile of the wanted kind at about this distance, looked for all the way round.
    private bool TryRing(in SignSurroundings around, IDreadGround ground, float distance, Floor floor, out Vector2 place)
    {
        const int Tries = 24;
        float from = this.Next() * MathF.Tau;
        for (int i = 0; i < Tries; i++)
        {
            (float sin, float cos) = MathF.SinCos(from + (i * MathF.Tau / Tries));
            Vector2 at = around.Hero + (new Vector2(cos, sin * 0.6f) * distance);
            int tileX = (int)MathF.Floor(at.X / around.TileSize);
            int tileY = (int)MathF.Floor(at.Y / around.TileSize);
            bool fits = floor switch
            {
                Floor.Water => ground.IsStillWater(tileX, tileY),
                Floor.Crystal => ground.IsCrystal(tileX, tileY),
                Floor.Beside => ground.IsClear(tileX, tileY) && (ground.IsRock(tileX + 1, tileY) || ground.IsRock(tileX - 1, tileY)),
                Floor.Open or _ => ground.IsClear(tileX, tileY),
            };
            place = new Vector2((tileX + 0.5f) * around.TileSize, (tileY + 0.5f) * around.TileSize);

            // The ring is flattened as the screen is; what must stay dark is still outside the light, and all of it on screen.
            Vector2 off = (place - around.Hero) / around.TileSize;
            bool seen = MathF.Abs(off.X) <= SeenAcross && MathF.Abs(off.Y) <= SeenUp;
            if (fits && seen && (floor is Floor.Water or Floor.Crystal || Vector2.Distance(around.Hero, place) > around.LightRadius + around.TileSize))
            {
                return true;
            }
        }

        place = default;
        return false;
    }

    private static bool IsCovering(in Sign sign, IDreadGround ground, float tileSize) => sign.Kind switch
    {
        SignKind.Eyes or SignKind.Shape or SignKind.Ripple or SignKind.LateReflection => ground.IsWarned(sign.Place),

        // The way of glows that go out is long: its start, its middle and its end.
        SignKind.GlowcapsDark => ground.IsWarned(sign.Place) || ground.IsWarned(sign.Place + (sign.Toward * tileSize * 5f)) ||
            ground.IsWarned(sign.Place + (sign.Toward * tileSize * 10f)),
        SignKind.None or SignKind.Steps or SignKind.Stone or SignKind.Drag or SignKind.Breath or SignKind.Knock or
            SignKind.Whisper or SignKind.Hush or SignKind.LanternSinks or SignKind.Groan or _ => false,
    };

    private static bool IsClearAt(IDreadGround ground, Vector2 place, float tileSize) =>
        ground.IsClear((int)MathF.Floor(place.X / tileSize), (int)MathF.Floor(place.Y / tileSize));

    private Vector2 AnyWay()
    {
        (float sin, float cos) = MathF.SinCos(this.Next() * MathF.Tau);
        return new Vector2(cos, sin);
    }

    // Xorshift: a number in [0, 1).
    private float Next()
    {
        _chance ^= _chance << 13;
        _chance ^= _chance >> 17;
        _chance ^= _chance << 5;
        return (_chance >> 8) * (1f / 16777216f);
    }
}
