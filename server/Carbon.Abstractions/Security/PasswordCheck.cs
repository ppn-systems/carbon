// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Security;

/// <summary>What checking a password against a <see cref="PasswordVerifier"/> found.</summary>
public enum PasswordCheck
{
    /// <summary>The password is not the one, or the stored value cannot be read.</summary>
    Wrong = 0,

    /// <summary>The password is right.</summary>
    Right = 1,

    /// <summary>The password is right, and it was hashed with fewer rounds than the setting asks for today.</summary>
    RightButCheap = 2,
}
