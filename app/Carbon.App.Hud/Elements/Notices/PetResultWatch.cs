// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Hud.Activities.Pets;
using Carbon.App.Hud.Common.Toasts;

namespace Carbon.App.Hud.Elements.Notices;

/// <summary>Says each result the server gave about a pet, once (ADR-104).</summary>
internal sealed class PetResultWatch(ToastFeedWidget feed)
{
    private uint _told;

    public void Step(IPetSession petsFeature)
    {
        PetView pets = petsFeature.View;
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
