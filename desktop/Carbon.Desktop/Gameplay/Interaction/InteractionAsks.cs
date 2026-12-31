// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>What the interact key asks of the server, by what it acts on.</summary>
internal readonly record struct InteractionAsks(
    IHeroRequests Hero,
    IBuildingRequests Building,
    IFurnaceSession Smelting,
    IChestSession Storage,
    ITraderSession Trading,
    IMailSession Mail,
    ISocialSession Social);
