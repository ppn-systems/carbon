// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;

namespace Carbon.Desktop.Hud.Activities.Quests.Presentation;

/// <summary>
/// The head of a villager for the cell beside the words: the whole figure, staff and all, would be small there. The last
/// rig's head is kept, so a new one is built only when the art changes.
/// </summary>
internal sealed class SpeakerHead
{
    private CompiledVectorRig? _source;
    private CompiledVectorRig? _head;

    public CompiledVectorRig Of(CompiledVectorRig rig)
    {
        ArgumentNullException.ThrowIfNull(rig);
        if (!ReferenceEquals(rig, _source) || _head is null)
        {
            _source = rig;
            _head = rig.Without(
                VectorBoneId.Root, VectorBoneId.Cape, VectorBoneId.Tail, VectorBoneId.LegLeft, VectorBoneId.LegRight,
                VectorBoneId.Body, VectorBoneId.ArmBack, VectorBoneId.ArmFront, VectorBoneId.Aura);
        }

        return _head;
    }
}
