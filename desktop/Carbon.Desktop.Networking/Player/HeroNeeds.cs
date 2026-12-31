// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Networking.Player;

/// <summary>The hero's hunger and rest.</summary>
internal sealed class HeroNeeds : INeedsView
{
    /// <summary>Initializes the needs of a hero the server has said nothing of.</summary>
    public HeroNeeds() => this.Reset();

    /// <inheritdoc/>
    public float Food { get; private set; }

    /// <inheritdoc/>
    public float MaxFood { get; private set; }

    /// <inheritdoc/>
    public byte HungerState { get; private set; }

    /// <inheritdoc/>
    public bool FoodPoisoned { get; private set; }

    /// <inheritdoc/>
    public float EatProgress { get; private set; }

    /// <inheritdoc/>
    public float Rest { get; private set; }

    /// <inheritdoc/>
    public float MaxRest { get; private set; }

    /// <inheritdoc/>
    public byte RestState { get; private set; }

    /// <inheritdoc/>
    public RestMode RestMode { get; private set; }

    /// <inheritdoc/>
    public RestPicture RestPicture { get; set; }

    /// <inheritdoc/>
    public uint SoakMilliseconds { get; private set; }

    /// <inheritdoc/>
    public uint SoakSerial { get; private set; }

    /// <summary>Forgets what was told.</summary>
    public void Reset()
    {
        this.RestPicture = default;
        this.Food = 100f;
        this.MaxFood = 100f;
        this.HungerState = 0;
        this.FoodPoisoned = false;
        this.EatProgress = -1f;
        this.Rest = 100f;
        this.MaxRest = 100f;
        this.RestState = 0;
        this.RestMode = RestMode.None;
        this.SoakMilliseconds = 0U;
    }

    /// <summary>Takes the count of a soak that started or ended.</summary>
    public void Take(SoakChangedEvent soak)
    {
        this.SoakMilliseconds = soak.Milliseconds;
        this.SoakSerial++;
    }

    /// <summary>Takes its share of the hero's numbers; a part the server left out stays.</summary>
    public void Take(PlayerStatsChangedEvent stats)
    {
        if (stats.MaxFood > 0f)
        {
            this.Food = stats.Food;
            this.MaxFood = stats.MaxFood;
            this.HungerState = stats.HungerState;
            this.FoodPoisoned = stats.FoodPoisoned;
            this.EatProgress = stats.EatProgress;
        }

        if (stats.MaxRest > 0f)
        {
            this.Rest = stats.Rest;
            this.MaxRest = stats.MaxRest;
            this.RestState = stats.RestState;
            this.RestMode = stats.RestMode;
        }
    }
}
