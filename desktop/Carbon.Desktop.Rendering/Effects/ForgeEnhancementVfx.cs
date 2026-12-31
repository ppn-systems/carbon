// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Rendering.Effects.Forge;
using Carbon.Desktop.Rendering.Effects.Forge.Outcomes;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// The forge window's stage (ADR-024): the hammer charges over the item while the server rolls, and when its answer
/// arrives the last blow plays that outcome. It only displays answers; it never decides them. It keeps the beat
/// (<see cref="SmithTimeline{TResult}"/>), raises its sounds and hands each frame to the painters in
/// <c>Effects/Forge</c>. Drawing allocates nothing.
/// </summary>
public sealed class ForgeEnhancementVfx
{
    /// <summary>Minimum charge-up before the outcome plays (three strikes).</summary>
    public const float ChargeDuration = SmithTimeline<EnhancementOutcome>.WorkDuration;

    /// <summary>Seconds the outcome effect lasts.</summary>
    public const float OutcomeDuration = 1.6f;

    /// <summary>Seconds into a success at which its new level stands.</summary>
    public const float NewLevelSeconds = 0.3f;

    private readonly SmithTimeline<EnhancementOutcome> _timeline = new(OutcomeDuration);
    private readonly StageItem _item = new();
    private readonly StageItem _turned = new();
    private byte _level;
    private byte _after;
    private EnchantGlow _glow;

    /// <summary>Raised on every sound beat (charge start, each strike, the outcome).</summary>
    public event Action<ForgeSfxCue>? SfxCue;

    /// <summary>Gets whether the hammer is charging or an outcome is playing.</summary>
    public bool IsActive => _timeline.Phase != SmithPhase.Idle;

    /// <summary>Gets whether the item has broken and is no longer whole on the anvil.</summary>
    public bool HidesItem => this.PlayingOutcome == EnhancementOutcome.Destroyed && _timeline.Time > BrokenPainter.BreaksAt;

    /// <summary>Gets whether the effect is a screenshot preview rather than a server result.</summary>
    public bool IsPreview => _timeline.IsPreview;

    /// <summary>Gets the outcome being played, or <see cref="EnhancementOutcome.None"/>.</summary>
    public EnhancementOutcome PlayingOutcome => _timeline.Phase == SmithPhase.Resolved ? _timeline.Result : EnhancementOutcome.None;

    /// <summary>Gets the seconds the outcome has been playing, 0 while none plays.</summary>
    public float OutcomeSeconds => this.PlayingOutcome == EnhancementOutcome.None ? 0f : _timeline.Time;

    /// <summary>Starts the charge-up when the client sends a series of at most <paramref name="attempts"/> attempts.</summary>
    public void BeginCharge(int attempts = 1)
    {
        _timeline.Begin(SmithRhythm.Of(attempts));
        this.SfxCue?.Invoke(ForgeSfxCue.ChargeStart);
    }

    /// <summary>
    /// Shows one frame of the effect for screenshot review (<c>CARBON_FORGE_PREVIEW</c>): the charge-up when
    /// <paramref name="outcome"/> is <see cref="EnhancementOutcome.None"/>, otherwise that outcome, at
    /// <paramref name="seconds"/>. With <paramref name="freeze"/> the time stays fixed. Visual only; nothing is sent.
    /// </summary>
    /// <param name="outcome">Outcome to show, or none for the charge-up.</param>
    /// <param name="seconds">Time into the phase.</param>
    /// <param name="freeze">Whether time stays fixed.</param>
    public void Preview(EnhancementOutcome outcome, float seconds, bool freeze) =>
        _timeline.Preview(outcome == EnhancementOutcome.None ? SmithPhase.Working : SmithPhase.Resolved, outcome, seconds, freeze);

    /// <summary>Advances the effect and picks up a new server result.</summary>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="resultSerial">The session's forge result counter.</param>
    /// <param name="latestOutcome">The session's latest forge outcome, of the series as a whole.</param>
    /// <param name="latestLevel">The level that outcome left.</param>
    public void Update(float dt, uint resultSerial, EnhancementOutcome latestOutcome, byte latestLevel = 0)
    {
        _after = latestLevel;
        SmithBeats beats = _timeline.Update(dt, resultSerial, latestOutcome, playUnasked: true);
        if ((beats & SmithBeats.Blow) != 0)
        {
            this.SfxCue?.Invoke(ForgeSfxCue.HammerStrike);
        }

        if ((beats & SmithBeats.Resolved) != 0)
        {
            this.SfxCue?.Invoke(ForgeSfxCue.HammerStrike);
            this.SfxCue?.Invoke(_timeline.Result switch
            {
                EnhancementOutcome.Success => ForgeSfxCue.SuccessChime,
                EnhancementOutcome.Downgrade => ForgeSfxCue.Crack,
                EnhancementOutcome.Destroyed => ForgeSfxCue.Shatter,
                EnhancementOutcome.NoChange or EnhancementOutcome.None => ForgeSfxCue.DullClank,
                _ => ForgeSfxCue.DullClank,
            });
        }
    }

    /// <summary>Draws the whole stage: the smithy, the anvil, the item and what the hammer does to it.</summary>
    internal void Draw(GeometryBatch batch, in SmithStageFrame frame)
    {
        ArgumentNullException.ThrowIfNull(batch);

        // While the work plays the bag may already hold the answer's level: the stage keeps the one it started from.
        if (!this.IsActive || _timeline.IsPreview)
        {
            _level = frame.Level;
            _glow = frame.Glow;
        }

        _item.Show(frame.Item, _level);
        float time = _timeline.Time;
        EnhancementOutcome outcome = this.PlayingOutcome;
        StageStyle style = frame.Style;
        HammerBeat beat = _timeline.Phase switch
        {
            SmithPhase.Working => HammerChoreography.Charge(time, in style, _timeline.Rhythm.Period),
            SmithPhase.Resolved => HammerChoreography.Outcome(time, outcome, in style),
            SmithPhase.Idle => HammerBeat.Rest,
            _ => HammerBeat.Rest,
        };

        bool turned = (outcome == EnhancementOutcome.Success && time >= SuccessPainter.TurnsAt)
            || (outcome == EnhancementOutcome.Downgrade && time >= DowngradePainter.TurnsAt);
        ColorRgba rim = StageItem.RimOf(turned ? this.Turned(outcome) : _level, _glow, frame.Time, in style);
        SmithScene scene = SmithStage.Set(batch, in frame, _item.Cells, in beat, time, this.LightColour(), rim);
        this.PaintItem(in scene, outcome);
        scene.PaintHammer(beat.Pose);
        this.PaintOver(in scene, outcome);
    }

    /// <summary>The level <paramref name="outcome"/> leaves an item of <paramref name="level"/> at.</summary>
    internal static byte LevelAfter(EnhancementOutcome outcome, byte level) => outcome switch
    {
        EnhancementOutcome.Success => (byte)Math.Min(level + 1, byte.MaxValue),
        EnhancementOutcome.Downgrade => (byte)Math.Max(level - 1, 0),
        EnhancementOutcome.NoChange or EnhancementOutcome.Destroyed or EnhancementOutcome.None => level,
        _ => level,
    };

    // The level the item takes: a series may drop more than one, which only its answer knows.
    private byte Turned(EnhancementOutcome outcome) => _timeline.IsPreview ? LevelAfter(outcome, _level) : _after;

    // The forge's fire, until a success reaches +10: then the light takes the colour of the item's new sheen.
    private ColorRgba LightColour()
    {
        byte after = this.Turned(this.PlayingOutcome);
        return this.PlayingOutcome == EnhancementOutcome.Success && after >= EnhancementTierStyles.MaxLevel
            ? ColorRgba.MixKeepingAlpha(ForgePalette.Fire, EnhancementTierStyles.Get(after).Accent, SmithMath.Share(_timeline.Time, 0.2f, 0.6f))
            : ForgePalette.Fire;
    }

    private void PaintItem(in SmithScene scene, EnhancementOutcome outcome)
    {
        switch (_timeline.Phase)
        {
            case SmithPhase.Working:
                ChargePainter.Paint(in scene, _timeline.Rhythm);
                break;
            case SmithPhase.Resolved:
                switch (outcome)
                {
                    case EnhancementOutcome.Success:
                        _turned.Show(_item.Art, this.Turned(outcome));
                        SuccessPainter.Paint(in scene, _turned.Cells);
                        break;
                    case EnhancementOutcome.Downgrade:
                        _turned.Show(_item.Art, this.Turned(outcome));
                        DowngradePainter.Paint(in scene, _item.Crack, _turned.Cells);
                        break;
                    case EnhancementOutcome.Destroyed:
                        BrokenPainter.Paint(in scene, _item.Pieces);
                        break;
                    case EnhancementOutcome.NoChange:
                    case EnhancementOutcome.None:
                    default:
                        NoChangePainter.Paint(in scene);
                        break;
                }

                break;
            case SmithPhase.Idle:
            default:
                scene.PaintItem(default(PlainShade));
                break;
        }
    }

    private void PaintOver(in SmithScene scene, EnhancementOutcome outcome)
    {
        if (_timeline.Phase == SmithPhase.Working)
        {
            ChargePainter.PaintSparks(in scene, _timeline.Rhythm);
            return;
        }

        switch (outcome)
        {
            case EnhancementOutcome.Success:
                SparkPainter.Paint(in scene, scene.Time, 101, 14, 1.15f, ForgePalette.FireCore, ForgePalette.Gold);
                SuccessPainter.PaintRain(in scene);
                break;
            case EnhancementOutcome.NoChange:
                NoChangePainter.PaintOver(in scene);
                break;
            case EnhancementOutcome.Downgrade:
                DowngradePainter.PaintOver(in scene);
                break;
            case EnhancementOutcome.Destroyed:
                BrokenPainter.PaintOver(in scene);
                break;
            case EnhancementOutcome.None:
            default:
                break;
        }
    }
}
