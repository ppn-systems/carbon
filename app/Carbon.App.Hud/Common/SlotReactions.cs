// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Ui.Skin;

namespace Carbon.App.Hud.Common;

/// <summary>
/// The short answers of the nine hotbar and nine skill slots (docs/art/hud-ui.md): a press, a gain and a cooldown that is
/// ready again. Changes are found by comparing what a slot holds now with what it held before, never on the first look, and
/// every timer lives in a fixed array, so a steady frame allocates nothing. Times come from the HUD's animation clock.
/// </summary>
internal sealed class SlotReactions
{
    /// <summary>Hotbar slots, the first nine timers.</summary>
    internal const int HotbarSlots = 9;

    /// <summary>All slots: the hotbar's and then the skill bar's.</summary>
    internal const int SlotCount = HotbarSlots * 2;

    /// <summary>Seconds after the first look at the hotbar in which changes are taken as the character arriving.</summary>
    internal const float ArmSeconds = 1f;

    /// <summary>Seconds the icon takes to sink, and then to come back.</summary>
    internal const float PressDownSeconds = 0.06f;

    internal const float PressUpSeconds = 0.1f;

    /// <summary>Seconds the ring of a press lasts.</summary>
    internal const float RingSeconds = 0.18f;

    /// <summary>Seconds a gained icon takes to shrink back, and its count takes to rise.</summary>
    internal const float GainSeconds = 0.18f;

    internal const float GainLabelSeconds = 0.5f;

    /// <summary>Seconds the icon of a skill that is ready again is white, before its pop.</summary>
    internal const float ReadyWhiteSeconds = 0.09f;

    /// <summary>Seconds of the pop of a skill that is ready again.</summary>
    internal const float ReadySeconds = 0.18f;

    private const float PressScale = 0.92f;
    private const float GainScale = 1.25f;
    private const float ReadyScale = 1.12f;
    private const float PressRingGrow = 6f;
    private const float StaticRingGrow = 3f;
    private const float LabelRise = 14f;
    private const float FlashShare = 0.35f;
    private const float Old = 1000f;

    private readonly float[] _press = new float[SlotCount];
    private readonly float[] _gain = new float[SlotCount];
    private readonly float[] _ready = new float[SlotCount];
    private readonly int[] _gained = new int[HotbarSlots];
    private readonly uint[] _itemIds = new uint[HotbarSlots];
    private readonly int[] _counts = new int[HotbarSlots];
    // How much of each item's next gain is another picture's to tell.
    private readonly uint[] _quiet = new uint[HotbarSlots];
    private readonly int[] _quietCounts = new int[HotbarSlots];
    private readonly ushort[] _skillIds = new ushort[HotbarSlots];
    private readonly bool[] _coolingDown = new bool[HotbarSlots];
    private float _time = float.NaN;
    private float _firstLook = float.NaN;
    private int _selected = -1;

    internal SlotReactions()
    {
        Array.Fill(_press, Old);
        Array.Fill(_gain, Old);
        Array.Fill(_ready, Old);
    }

    /// <summary>Gets the timer of the skill bar's slot <paramref name="slot"/>.</summary>
    internal static int Skill(int slot) => HotbarSlots + slot;

    /// <summary>Advances every timer to <paramref name="time"/>; a second call with the same time changes nothing.</summary>
    internal void Step(float time)
    {
        float dt = float.IsNaN(_time) ? 0f : MathF.Max(0f, time - _time);
        _time = time;
        for (int i = 0; i < SlotCount; i++)
        {
            _press[i] += dt;
            _gain[i] += dt;
            _ready[i] += dt;
        }
    }

    /// <summary>Starts the press of a slot (a key or a click).</summary>
    internal void Press(int slot)
    {
        if ((uint)slot < SlotCount)
        {
            _press[slot] = 0f;
        }
    }

    /// <summary>
    /// Keeps <paramref name="count"/> of the gain of <paramref name="itemId"/> off the bar, whether it began to rise just
    /// now or comes with the next look: something else is about to show it. What is gained beside it still shows.
    /// </summary>
    internal void Quiet(uint itemId, int count)
    {
        for (int i = 0; i < HotbarSlots; i++)
        {
            if (_itemIds[i] == itemId && _gain[i] < GainSeconds)
            {
                int taken = Math.Min(count, _gained[i]);
                _gained[i] -= taken;
                count -= taken;
                _gain[i] = _gained[i] == 0 ? Old : _gain[i];
            }
        }

        int at = Array.IndexOf(_quiet, itemId);
        at = at >= 0 ? at : Array.IndexOf(_quiet, 0U);
        if (at >= 0 && count > 0)
        {
            _quiet[at] = itemId;
            _quietCounts[at] += count;
        }
    }

    /// <summary>
    /// Forgets what the slots showed, so the next look is the first one again: what a bag holds when it arrives is no gain.
    /// </summary>
    internal void ForgetHotbar()
    {
        _firstLook = float.NaN;
        _selected = -1;
        Array.Clear(_itemIds);
        Array.Clear(_counts);
        Array.Fill(_gain, Old, 0, HotbarSlots);
    }

    /// <summary>
    /// Compares the hotbar with the last look: a newly selected or a used-up slot is pressed, and a quantity that rose, or an
    /// item that was not on the bar before, is a gain. Moving a stack between slots is no gain.
    /// </summary>
    /// <param name="itemIds">The nine item ids, 0 for an empty slot.</param>
    /// <param name="counts">The nine quantities.</param>
    /// <param name="selected">The selected slot.</param>
    /// <param name="loaded">Whether the bag has arrived; until then nothing is observed.</param>
    internal void ObserveHotbar(ReadOnlySpan<uint> itemIds, ReadOnlySpan<int> counts, int selected, bool loaded = true)
    {
        if (!loaded)
        {
            this.ForgetHotbar();
            return;
        }

        bool looked = !float.IsNaN(_firstLook);
        if (!looked)
        {
            _firstLook = _time;
        }

        bool armed = looked && _time - _firstLook >= ArmSeconds;
        for (int i = 0; armed && i < HotbarSlots; i++)
        {
            uint id = itemIds[i];
            if (id == 0U)
            {
                continue;
            }

            int rise = id == _itemIds[i] ? counts[i] - _counts[i] : counts[i];
            int total = Total(itemIds, counts, id) - Total(_itemIds, _counts, id);
            int gained = Math.Min(rise, total);
            int quiet = Array.IndexOf(_quiet, id);
            if (gained > 0 && quiet >= 0)
            {
                int taken = Math.Min(gained, _quietCounts[quiet]);
                _quietCounts[quiet] -= taken;
                gained -= taken;
            }

            if (gained > 0)
            {
                _gained[i] = gained;
                _gain[i] = 0f;
            }
        }

        if (armed)
        {
            if (selected != _selected)
            {
                this.Press(selected);
            }
            else if ((uint)selected < HotbarSlots && _itemIds[selected] != 0U && itemIds[selected] == _itemIds[selected] && counts[selected] < _counts[selected])
            {
                this.Press(selected);
            }
        }

        itemIds[..HotbarSlots].CopyTo(_itemIds);
        counts[..HotbarSlots].CopyTo(_counts);
        _selected = selected;
        Array.Clear(_quiet);
        Array.Clear(_quietCounts);
    }

    /// <summary>
    /// Compares a skill slot's cooldown with the last look: starting one is a press, the end of one is ready again.
    /// </summary>
    internal void ObserveSkill(int slot, ushort skillId, float cooldown)
    {
        bool cooling = cooldown > 0.02f;
        if (_skillIds[slot] == skillId)
        {
            if (cooling && !_coolingDown[slot])
            {
                this.Press(Skill(slot));
            }
            else if (!cooling && _coolingDown[slot])
            {
                _ready[Skill(slot)] = 0f;
            }
        }

        _skillIds[slot] = skillId;
        _coolingDown[slot] = cooling;
    }

    /// <summary>Gets the scale of a slot's icon: down and back on a press, large and settling on a gain.</summary>
    internal float IconScale(int slot, bool reduceMotion)
    {
        if (reduceMotion)
        {
            return 1f;
        }

        float scale = 1f;
        float press = _press[slot];
        if (press < PressDownSeconds)
        {
            scale = float.Lerp(1f, PressScale, press / PressDownSeconds);
        }
        else if (press < PressDownSeconds + PressUpSeconds)
        {
            scale = float.Lerp(PressScale, 1f, UiMotion.EaseOutBack((press - PressDownSeconds) / PressUpSeconds));
        }

        float gain = _gain[slot];
        return gain < GainSeconds ? scale * float.Lerp(GainScale, 1f, UiMotion.EaseOutCubic(gain / GainSeconds)) : scale;
    }

    /// <summary>Gets the ring of a press: how far it reaches past the slot and how strong it is.</summary>
    internal bool TryPressRing(int slot, bool reduceMotion, out float grow, out float alpha)
    {
        float t = _press[slot] / RingSeconds;
        grow = reduceMotion ? StaticRingGrow : PressRingGrow * UiMotion.EaseOutCubic(t);
        alpha = Math.Clamp(1f - t, 0f, 1f);
        return t < 1f;
    }

    /// <summary>Gets the rising count of a gain: the amount, how far it has risen and how strong it is.</summary>
    internal bool TryGain(int slot, bool reduceMotion, out int amount, out float rise, out float alpha)
    {
        float t = _gain[slot] / GainLabelSeconds;
        amount = _gained[slot];
        rise = reduceMotion ? 0f : LabelRise * UiMotion.EaseOutCubic(t);
        alpha = Math.Clamp((1f - t) * 3f, 0f, 1f);
        return t < 1f && amount > 0;
    }

    /// <summary>Gets the scale of a skill slot that just became ready; <paramref name="slot"/> counts within the skill bar.</summary>
    internal float ReadyPop(int slot, bool reduceMotion)
    {
        float since = _ready[Skill(slot)] - ReadyWhiteSeconds;
        return reduceMotion || since < 0f || since >= ReadySeconds ? 1f : float.Lerp(ReadyScale, 1f, UiMotion.EaseOutCubic(since / ReadySeconds));
    }

    /// <summary>Gets how white the icon of a skill that just became ready is; the slot counts within the skill bar.</summary>
    internal float ReadyWhite(int slot, bool reduceFlashes) =>
        _ready[Skill(slot)] >= ReadyWhiteSeconds ? 0f : reduceFlashes ? FlashShare : 1f;

    /// <summary>Gets how strong the ring of a skill that is ready again still is; the slot counts within the skill bar.</summary>
    internal bool TryReadyRing(int slot, bool reduceFlashes, out float alpha)
    {
        float since = _ready[Skill(slot)] - ReadyWhiteSeconds;
        alpha = since < 0f ? 0f : Math.Clamp(1f - (since / ReadySeconds), 0f, 1f) * (reduceFlashes ? FlashShare : 1f);
        return alpha > 0f;
    }

    private static int Total(ReadOnlySpan<uint> itemIds, ReadOnlySpan<int> counts, uint id)
    {
        int total = 0;
        for (int i = 0; i < HotbarSlots; i++)
        {
            total += itemIds[i] == id ? counts[i] : 0;
        }

        return total;
    }
}
