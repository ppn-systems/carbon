// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities.Pets;
using Carbon.Contracts.Entities.Pets.S2C;
using Carbon.Desktop.Networking.Activities;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>pet:&lt;state&gt;</c>: a stable with <c>three</c> pets, <c>one</c> or <c>none</c>, one <c>knocked</c> out, or a pet
/// <c>fed</c> or <c>level</c>led after a moment so the frames show its answer. The stable is told once, and once more at
/// the moment: each telling raises its notice.
/// </summary>
internal sealed class PetPreview(PreviewSeed seed) : UiPreview
{
    // The capture is taken on the twentieth frame, so a moment starts just after it.
    private const int MomentFrame = 21;

    private int _frame;

    public override Vector2? Apply(in PreviewFrame frame)
    {
        if (seed.Session.Pets is not PetSession pets)
        {
            return null;
        }

        _frame++;
        if (_frame == 2)
        {
            this.Tell(pets, PetResult.None, fed: false, grown: false);
            seed.Hud.PetsWindow.Open(seed.Session.Pets);
        }
        else if (_frame == MomentFrame && seed.Argument is "fed" or "level")
        {
            bool fed = seed.Argument == "fed";
            this.Tell(pets, fed ? PetResult.Fed : PetResult.LevelUp, fed, grown: !fed);
        }

        return null;
    }

    private void Tell(PetSession pets, PetResult result, bool fed, bool grown)
    {
        int count = seed.Argument == "none" ? 0 : seed.Argument == "one" ? 1 : 3;
        ushort[] species = [131, 101, 123];
        PetTrait[] traits = [PetTrait.Prospect, PetTrait.Fetch, PetTrait.Warn];
        byte[] levels = [(byte)(grown ? 20 : 19), 3, 12];
        uint[] experience = [grown ? 0U : 700U, 40U, 210U];
        uint[] next = [(uint)(grown ? 800 : 760), 120U, 480U];
        byte[] fullness = [(byte)(fed ? 90 : 45), 0, 72];
        byte[] health = [100, 80, (byte)(seed.Argument == "knocked" ? 0 : 100)];
        uint[] away = [0U, 0U, seed.Argument == "knocked" ? 161_000U : 0U];
        using PetsChangedEvent status = new()
        {
            Result = result,
            Presence = count == 0 ? PetPresence.None : PetPresence.Following,
            ActiveSlot = (byte)(count == 0 ? 255 : seed.Argument == "knocked" ? 2 : 0),
            Pets = new ReadOnlyMemory<PetWire>(
            [
                .. species.Select((id, i) => new PetWire
                {
                    Species = id,
                    Trait = traits[i],
                    Level = levels[i],
                    Experience = experience[i],
                    ExperienceToNext = next[i],
                    Fullness = fullness[i],
                    Health = health[i],
                    KnockedOutMs = away[i],
                }),
            ], 0, count),
        };
        pets.OnStatus(status);
    }
}
