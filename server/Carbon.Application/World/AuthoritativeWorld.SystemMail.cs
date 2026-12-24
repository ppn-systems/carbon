// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Rift;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    /// <summary>Gets or sets the post that carries what a rift could not put in a bag (ADR-120).</summary>
    public ISystemMail? SystemMail
    {
        get => _rift.Mail;
        set => _rift.Mail = value;
    }
}
