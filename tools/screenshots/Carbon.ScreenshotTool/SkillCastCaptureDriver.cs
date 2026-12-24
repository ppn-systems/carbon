// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Casts one skill before a capture (<c>CARBON_CAPTURE_CAST=&lt;skillId&gt;</c>), so its effects are on screen beside the hero:
/// uses the skill scroll held in the first hotbar slot, then casts the skill it taught due east. Both are ordinary requests,
/// so the server decides what happens;
/// a town refuses both, so the scenario stands on open ground.
/// </summary>
/// <param name="session">The world session.</param>
internal sealed class SkillCastCaptureDriver(IWorldSession session)
{
    private const int FirstFrame = 40;

    /// <summary>Frames between two tries, longer than the use of a scroll.</summary>
    private const int Step = 30;
    private const int LastFrame = 400;

    private readonly ushort _skillId =
        ushort.TryParse(Environment.GetEnvironmentVariable("CARBON_CAPTURE_CAST"), NumberStyles.None, CultureInfo.InvariantCulture, out ushort id) ? id : (ushort)0;

    private bool _cast;

    /// <summary>Once per frame: takes the next step when it is due.</summary>
    public void Update(int frame)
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
            session.SelectHotbarSlot(0);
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
    public bool IsCaptureWaiting(int frame) => _skillId != 0 && !_cast && frame < LastFrame;
}
