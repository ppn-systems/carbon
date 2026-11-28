// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Landmarks;

/// <summary>Lays out the structures of one kind of point of interest.</summary>
public interface ILandmarkPlanner
{
    /// <summary>Adds the structures and fields of the point of interest to the context.</summary>
    /// <param name="context">The point of interest, terrain access and the layout being built.</param>
    void Plan(LandmarkPlanContext context);
}
