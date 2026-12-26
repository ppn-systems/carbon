// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// Casts one skill before a capture (<c>CARBON_CAPTURE_CAST=&lt;skillId&gt;</c>), so its effects are on screen beside the hero:
/// uses the skill scroll held in the first hotbar slot, then casts the skill it taught due east. Both are ordinary requests,
/// so the server decides what happens;
/// a town refuses both, so the scenario stands on open ground.
/// </summary>
/// <param name="session">The world session.</param>
/// <param name="requested">The value of <c>CARBON_CAPTURE_CAST</c>; unset or empty leaves this idle.</param>
internal sealed class SkillCastCaptureDriver(IWorldSession session, string? requested) : CaptureDriver
{
    private const int FirstFrame = 40;

    /// <summary>Frames between two tries, longer than the use of a scroll.</summary>
    private const int Step = 30;
    private const int LastFrame = 400;

    private readonly ushort _skillId =
        ushort.TryParse(requested, NumberStyles.None, CultureInfo.InvariantCulture, out ushort id) ? id : (ushort)0;

    private bool _cast;

    /// <summary>Gets what was asked for and not cast, or <see langword="null"/>. A value that names no skill fails too.</summary>
    public override string? Failure => !string.IsNullOrEmpty(requested) && !_cast ? $"skill '{requested}' was not cast" : null;

    /// <summary>Once per frame: takes the next step when it is due.</summary>
    public override void Update(int frame)
    {
        if (_skillId == 0 || _cast)
        {
            return;
        }

        if (frame < FirstFrame || frame % Step != 0)
        {
            return;
        }

        Vector2 aim = session.LocalPlayerInterpolatedPosition + new Vector2(96f, 0f);
        if (session.GetSkillRank(_skillId) == 0)
        {
            session.Bag.SelectHotbarSlot(0);
            _ = session.TryTriggerPrimaryAction(aim, out _);
        }
        else
        {
            _cast = session.TryCastSkill(_skillId, aim);
            if (_cast)
            {
                Console.WriteLine($"[Subject] skill {_skillId} cast at frame {frame}");
            }
        }
    }

    /// <summary>Gets whether the capture should still wait for the cast.</summary>
    public override bool IsCaptureWaiting(in CaptureFrame view) => _skillId != 0 && !_cast && view.Frame < LastFrame;
}
