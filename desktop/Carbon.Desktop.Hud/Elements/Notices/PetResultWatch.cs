// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Activities.Pets;
using Carbon.Desktop.Hud.Common.Toasts;

namespace Carbon.Desktop.Hud.Elements.Notices;

/// <summary>Says each result the server gave about a pet, once (ADR-104).</summary>
internal sealed class PetResultWatch(ToastFeedWidget feed)
{
    private uint _told;

    public void Step(IWorldReadModel world)
    {
        PetView pets = world.Pets.View;
        if (pets.Serial == _told)
        {
            return;
        }

        _told = pets.Serial;
        if (PetText.Result(pets.Result) is { } message)
        {
            feed.Push(message, PetText.IsGood(pets.Result) ? NoticeTone.Success : NoticeTone.Info);
        }
    }
}
