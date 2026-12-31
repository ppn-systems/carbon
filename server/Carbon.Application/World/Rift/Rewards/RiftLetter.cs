// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Rift.Rewards;

/// <summary>A reward waiting to be mailed once the progress that earned it is stored.</summary>
internal sealed record RiftLetter(Guid CharacterId, string CharacterName, ItemSlot[] Items);
