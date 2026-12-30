// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Effects.Forge;
using Carbon.Desktop.Rendering.Effects.Forge.Outcomes;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// The repair window's stage (ADR-028), the same place as the forge's: while the server checks the repair the hammer
/// gives short blows and the item's cuts close, and the durability bar creeps up; a success fills the bar and runs a
/// glint along the item, a refusal clanks and drains the bar back. It only shows the answer; it never decides it.
/// Drawing allocates nothing.
/// </summary>
public sealed class RepairVfx
{
    /// <summary>Minimum work before the answer plays (three strikes).</summary>
    public const float WorkDuration = SmithTimeline<bool>.WorkDuration;

    /// <summary>Seconds the success or refusal effect lasts.</summary>
    public const float ResultDuration = 1.2f;

    /// <summary>Share of the planned gain the bar shows while the server works.</summary>
    public const float WorkFillShare = 0.6f;

    private const float FillTime = 0.45f;

    private readonly SmithTimeline<bool> _timeline = new(ResultDuration);
    private readonly StageItem _item = new();
    private float _from;
    private float _to;

    /// <summary>Gets whether the hammer is working or a result is playing.</summary>
    public bool IsActive => _timeline.Phase != SmithPhase.Idle;

    /// <summary>Gets whether the hammer is still waiting for the server.</summary>
    public bool IsWorking => _timeline.Phase == SmithPhase.Working;

    /// <summary>Gets whether the effect is a screenshot preview rather than a server answer.</summary>
    public bool IsPreview => _timeline.IsPreview;

    /// <summary>Gets whether a success is playing.</summary>
    public bool IsPlayingSuccess => _timeline.Phase == SmithPhase.Resolved && _timeline.Result;

    /// <summary>
    /// The opacity of the bar's white flash after a success; with <paramref name="reduceFlashes"/> it is scaled to 35 %
    /// (docs/art/look.md rule 8).
    /// </summary>
    public byte FlashAlpha(bool reduceFlashes)
    {
        float since = _timeline.Time - (FillTime * 0.6f);
        float strength = this.IsPlayingSuccess && since >= 0f ? MathF.Max(0f, 1f - (since / 0.55f)) : 0f;
        return (byte)(200f * strength * (reduceFlashes ? 0.35f : 1f));
    }

    /// <summary>Starts the work when the client sends a repair.</summary>
    /// <param name="fromFraction">Durability share before the repair (<c>0..1</c>).</param>
    /// <param name="toFraction">Durability share the repair would reach.</param>
    public void Begin(float fromFraction, float toFraction)
    {
        this.Aim(fromFraction, toFraction);
        _timeline.Begin();
    }

    /// <summary>
    /// Shows one frame for screenshot review (<c>CARBON_REPAIR_PREVIEW</c>): the work, or a success when
    /// <paramref name="success"/>, at <paramref name="seconds"/>. Visual only; nothing is sent.
    /// </summary>
    /// <param name="success">Whether to show the success instead of the work.</param>
    /// <param name="fromFraction">Durability share before.</param>
    /// <param name="toFraction">Durability share after.</param>
    /// <param name="seconds">Time into the phase.</param>
    /// <param name="freeze">Whether time stays fixed.</param>
    public void Preview(bool success, float fromFraction, float toFraction, float seconds, bool freeze)
    {
        this.Aim(fromFraction, toFraction);
        _timeline.Preview(success ? SmithPhase.Resolved : SmithPhase.Working, success, seconds, freeze);
    }

    /// <summary>Advances the effect and picks up a new server answer.</summary>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="resultSerial">The repair session's answer counter.</param>
    /// <param name="lastSucceeded">Whether the latest answer was a success.</param>
    public void Update(float dt, uint resultSerial, bool lastSucceeded) =>
        _ = _timeline.Update(dt, resultSerial, lastSucceeded, playUnasked: false);

    /// <summary>
    /// Returns the durability share the bar shows: <paramref name="idleFraction"/> when idle, creeping toward the planned
    /// value while working, filled to it on success, and drained back on a refusal.
    /// </summary>
    /// <param name="idleFraction">The item's current durability share.</param>
    /// <returns>The share to draw (<c>0..1</c>).</returns>
    public float GetBarFraction(float idleFraction)
    {
        float work = _from + ((_to - _from) * WorkFillShare);
        float time = _timeline.Time;
        return _timeline.Phase switch
        {
            SmithPhase.Working => float.Lerp(_from, work, SmithMath.EaseOut(MathF.Min(1f, time / WorkDuration))),
            SmithPhase.Resolved => float.Lerp(work, _timeline.Result ? _to : _from, SmithMath.EaseOut(MathF.Min(1f, time / FillTime))),
            SmithPhase.Idle => idleFraction,
            _ => idleFraction,
        };
    }

    /// <summary>
    /// Draws the whole stage. The frame's level is the item's forge level; an item drawn here is damaged, or was when the
    /// work began.
    /// </summary>
    internal void Draw(GeometryBatch batch, in SmithStageFrame frame)
    {
        ArgumentNullException.ThrowIfNull(batch);
        _item.Show(frame.Item, frame.Level);
        float time = _timeline.Time;
        StageStyle style = frame.Style;
        HammerBeat beat = _timeline.Phase switch
        {
            SmithPhase.Working => HammerChoreography.Mend(time, in style),
            SmithPhase.Resolved => HammerChoreography.Answer(time, in style),
            SmithPhase.Idle => HammerBeat.Rest,
            _ => HammerBeat.Rest,
        };

        ColorRgba rim = StageItem.RimOf(frame.Level, frame.Glow, frame.Time, in style);
        SmithScene scene = SmithStage.Set(batch, in frame, _item.Cells, in beat, time, ForgePalette.Fire, rim);
        switch (_timeline.Phase)
        {
            case SmithPhase.Working:
                MendPainter.PaintWork(in scene, _item.Scratches);
                scene.PaintHammer(beat.Pose);
                MendPainter.PaintWorkSparks(in scene);
                break;
            case SmithPhase.Resolved:
                MendPainter.PaintResult(in scene, _item.Scratches, _timeline.Result);
                scene.PaintHammer(beat.Pose);
                MendPainter.PaintResultOver(in scene, _timeline.Result);
                break;
            case SmithPhase.Idle:
            default:
                scene.PaintItem(new MendShade(_item.Scratches, Scratches.Count, 0f));
                scene.PaintHammer(beat.Pose);
                break;
        }
    }

    private void Aim(float fromFraction, float toFraction)
    {
        _from = Math.Clamp(fromFraction, 0f, 1f);
        _to = Math.Clamp(toFraction, _from, 1f);
    }
}
