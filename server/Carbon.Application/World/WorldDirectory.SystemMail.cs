// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Rift;

namespace Carbon.Application.World;

/// <summary>Gives every world the post that carries rift rewards (ADR-120).</summary>
public sealed partial class WorldDirectory
{
    /// <summary>Connects the post (boot, before players connect).</summary>
    public void AttachSystemMail(ISystemMail mail)
    {
        ArgumentNullException.ThrowIfNull(mail);
        for (int i = 0; i < _worldList.Count; i++)
        {
            _worldList[i].SystemMail = mail;
        }
    }
}
