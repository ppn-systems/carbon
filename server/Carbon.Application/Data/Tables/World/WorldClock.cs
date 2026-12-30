// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.World;

[Table("world_clocks")]
internal partial struct WorldClock
{
    [Key]
    public string WorldId;

    public long TimeMs;
    public bool Frozen;
    public float FrozenHour;
    public int MoonEvaluatedDay;
    public int MoonScheduledDay;
    public int MoonLastDay;
    public bool MoonCalled;
    public int NightEvent;
    public int NightPhase;
    public int Weather;
    public int WeatherLeftSeconds;
}
