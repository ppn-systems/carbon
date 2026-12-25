// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Menu.Joining;

/// <summary>The one request the join screen is waiting for.</summary>
internal enum JoinInFlight
{
    Nothing = 0,
    SignOut = 1,
    Probe = 2,
    SavedToken = 3,
    ContinueAs = 4,
    Password = 5,
    Registration = 6,
    Remember = 7,
    WorldEntry = 8,
}
