// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Entities;

namespace Carbon.Application.World.Replication.Messages.Inventory;

internal readonly record struct OutboundEquipmentChange(int RecipientsOffset, int RecipientsCount, EquipmentLook Look);
