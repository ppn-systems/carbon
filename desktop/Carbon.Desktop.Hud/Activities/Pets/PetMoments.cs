// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Pets;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Hud.ItemCells.Stage;

namespace Carbon.Desktop.Hud.Activities.Pets;

/// <summary>
/// A pet's answer (ADR-104): fed it hops and its gauge glides, a level gained swells and opens a ring. A result names no
/// pet, so the one is the pet whose food or level rose since the last word of the server.
/// </summary>
internal sealed class PetMoments
{
    public const float FedSeconds = 0.4f;
    public const float LevelSeconds = 0.5f;

    private const float Hop = 6f;
    private const float Swell = 1.4f;

    private readonly PetSlotView[] _known = new PetSlotView[PetWindowLayout.Cells];
    private int _count;
    private uint _serial;
    private bool _seen;
    private float _since = float.NaN;
    private int _from;

    /// <summary>Gets the result the moment is of, <see cref="PetResult.None"/> while there is none.</summary>
    public PetResult Result { get; private set; }

    /// <summary>Gets the pet the moment is of.</summary>
    public int Slot { get; private set; }

    /// <summary>Forgets: the window opens, and what happened before is not told again.</summary>
    public void Reset()
    {
        _seen = false;
        _count = 0;
        this.Result = PetResult.None;
        _since = float.NaN;
    }

    public void Follow(PetView pets, float time)
    {
        if (this.Result != PetResult.None && !(time - _since < Length(this.Result)))
        {
            this.Result = PetResult.None;
        }

        if (_seen && pets.Serial == _serial)
        {
            return;
        }

        for (int i = 0; _seen && pets.Result is PetResult.Fed or PetResult.LevelUp && i < Math.Min(_count, pets.Slots.Count); i++)
        {
            PetSlotView now = pets.Slots[i];
            bool rose = pets.Result == PetResult.Fed ? now.Fullness > _known[i].Fullness : now.Level > _known[i].Level;
            if (rose && now.Species == _known[i].Species)
            {
                this.Result = pets.Result;
                this.Slot = i;
                _from = _known[i].Fullness;
                _since = time;
                break;
            }
        }

        _seen = true;
        _serial = pets.Serial;
        _count = Math.Min(pets.Slots.Count, _known.Length);
        for (int i = 0; i < _count; i++)
        {
            _known[i] = pets.Slots[i];
        }
    }

    /// <summary>Gets the look of the moment of <paramref name="slot"/>, none for another pet.</summary>
    public StageMoment Look(int slot, float time, in ThingStageStyle style) =>
        this.Result == PetResult.None || slot != this.Slot
            ? StageMoment.None
            : StageMoment.At(_since, Length(this.Result), time, in style, Swell);

    /// <summary>Gets how far above its place a fed pet is.</summary>
    public float Lift(int slot, float time, in ThingStageStyle style) =>
        this.Result == PetResult.Fed && slot == this.Slot && !style.ReduceMotion
            ? MathF.Round(Hop * MathF.Max(0f, MathF.Sin(MathF.PI * this.Share(time, FedSeconds))))
            : 0f;

    /// <summary>Gets the share of food the gauge shows: it glides up after a meal.</summary>
    public float Fullness(int slot, int now, float time, in ThingStageStyle style)
    {
        if (this.Result != PetResult.Fed || slot != this.Slot || style.ReduceMotion)
        {
            return now / 100f;
        }

        float left = 1f - this.Share(time, FedSeconds);
        return (now + ((_from - now) * left * left)) / 100f;
    }

    /// <summary>Gets how far the ring of a new level has opened, 0 to 1.</summary>
    public float Opened(float time) => this.Share(time, LevelSeconds);

    private static float Length(PetResult result) => result == PetResult.Fed ? FedSeconds : LevelSeconds;

    private float Share(float time, float seconds) => Math.Clamp((time - _since) / seconds, 0f, 1f);
}
