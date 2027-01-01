// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Environment;

namespace Carbon.Application.World.Replication.Messages.Scene;

internal readonly record struct OutboundConstructionChange(int RecipientsOffset, int RecipientsCount, ConstructionSnapshot Construction);
