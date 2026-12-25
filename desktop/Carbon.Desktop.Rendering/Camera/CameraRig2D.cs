// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Camera;

/// <summary>
/// Manages smooth player tracking, user zoom bounds, and interior building framing on top of <see cref="Camera2D"/>.
/// </summary>
public sealed class CameraRig2D
{
    /// <summary>The zoom a new camera rests at.</summary>
    public const float RestingZoom = 1.95f;

    private const float MinZoom = 0.75f;
    private const float MaxZoom = 4.0f;
    private const float InteriorMinZoom = 1.65f;
    private const float InteriorMaxZoom = 2.35f;
    private const float InteriorPadX = 64f;
    private const float InteriorPadY = 96f;
    private const float InteriorHudBiasPx = 32f;
    private const float PlayerHeadMarginWorld = 44f;
    private const float PlayerFeetMarginWorld = 24f;
    private const float PlayerSideMarginWorld = 32f;

    /// <summary>
    /// Initializes a new instance of the <see cref="CameraRig2D"/> class.
    /// </summary>
    /// <param name="camera">Underlying 2D orthographic camera.</param>
    /// <param name="macroView">Whether to initialize zoomed out for macro biome inspection.</param>
    public CameraRig2D(Camera2D camera, bool macroView)
    {
        this.Camera = camera ?? throw new ArgumentNullException(nameof(camera));
        this.UserZoom = macroView ? 0.35f : RestingZoom;
        this.Camera.Zoom = this.UserZoom;
    }

    /// <summary>Gets the underlying orthographic camera.</summary>
    public Camera2D Camera { get; }

    /// <summary>Gets the player-controlled base zoom level.</summary>
    public float UserZoom { get; private set; }

    /// <summary>Gets the smoothed [0..1] interior camera blend factor.</summary>
    public float InteriorBlend { get; private set; }

    /// <summary>Gets the world-space bounds of the currently tracked interior room.</summary>
    public RectangleF InteriorRoom { get; private set; }

    /// <summary>Multiplies the user zoom by <paramref name="factor"/> within allowed bounds.</summary>
    public void AdjustZoom(float factor) =>
        this.UserZoom = Math.Clamp(this.UserZoom * factor, MinZoom, MaxZoom);

    /// <summary>Sets the user base zoom level explicitly within allowed bounds.</summary>
    public void SetZoom(float zoom) =>
        this.UserZoom = Math.Clamp(zoom, MinZoom, MaxZoom);

    /// <summary>Immediately centers the camera on <paramref name="worldPos"/> and clears interior blend.</summary>
    public void SnapTo(Vector2 worldPos)
    {
        this.Camera.Position = worldPos;
        this.InteriorBlend = 0f;
        this.Camera.Zoom = this.UserZoom;
    }

    /// <summary>Updates the camera viewport dimensions after a window resize.</summary>
    public void Resize(int width, int height)
    {
        if (width > 0 && height > 0)
        {
            this.Camera.ViewportSize = new Vector2(width, height);
        }
    }

    /// <summary>
    /// Updates camera focus and zoom, easing smoothly into building interiors when inside a room.
    /// </summary>
    public void Update(Vector2 playerPos, bool insideBuilding, in RectangleF buildingRoom, float rateDt)
    {
        if (insideBuilding)
        {
            this.InteriorRoom = buildingRoom;
        }

        float target = insideBuilding ? 1f : 0f;
        float blendSpeed = insideBuilding ? 6f : 4.5f;
        this.InteriorBlend += (target - this.InteriorBlend) * Math.Min(1f, rateDt * blendSpeed);
        if (!insideBuilding && this.InteriorBlend < 0.002f)
        {
            this.InteriorBlend = 0f;
        }

        Vector2 vp = this.Camera.ViewportSize;
        float roomWidth = MathF.Max(1f, this.InteriorRoom.Width);
        float roomHeight = MathF.Max(1f, this.InteriorRoom.Height);

        float fitZoomX = vp.X * 0.86f / (roomWidth + InteriorPadX);
        float fitZoomY = vp.Y * 0.72f / (roomHeight + InteriorPadY);
        float fitZoom = MathF.Min(fitZoomX, fitZoomY);

        float minInteriorZoom = MathF.Min(this.UserZoom, InteriorMinZoom);
        float interiorTargetZoom = Math.Clamp(fitZoom, minInteriorZoom, InteriorMaxZoom);

        float halfVisW = vp.X * 0.5f / MathF.Max(0.1f, interiorTargetZoom);
        float halfVisH = vp.Y * 0.5f / MathF.Max(0.1f, interiorTargetZoom);

        float roomCentreX = this.InteriorRoom.X + (roomWidth * 0.5f);
        float roomCentreY = this.InteriorRoom.Y + (roomHeight * 0.5f);
        float hudBiasY = InteriorHudBiasPx / MathF.Max(0.1f, interiorTargetZoom);

        float targetX = roomCentreX;
        if (roomWidth + InteriorPadX > halfVisW * 2f)
        {
            float minCamX = this.InteriorRoom.X - (InteriorPadX * 0.5f) + halfVisW;
            float maxCamX = this.InteriorRoom.Right + (InteriorPadX * 0.5f) - halfVisW;
            targetX = minCamX <= maxCamX
                ? Math.Clamp(playerPos.X, minCamX, maxCamX)
                : roomCentreX;
        }

        float targetY = roomCentreY + hudBiasY;
        if (roomHeight + InteriorPadY > halfVisH * 2f)
        {
            float minCamY = this.InteriorRoom.Y - (InteriorPadY * 0.5f) + halfVisH;
            float maxCamY = this.InteriorRoom.Bottom + (InteriorPadY * 0.5f) - halfVisH;
            targetY = minCamY <= maxCamY
                ? Math.Clamp(playerPos.Y + hudBiasY, minCamY, maxCamY)
                : roomCentreY + hudBiasY;
        }

        // Guarantee player head, feet, and sides stay within viewport bounds.
        float minPlayerCamX = playerPos.X + PlayerSideMarginWorld - halfVisW;
        float maxPlayerCamX = playerPos.X - PlayerSideMarginWorld + halfVisW;
        if (minPlayerCamX <= maxPlayerCamX)
        {
            targetX = Math.Clamp(targetX, minPlayerCamX, maxPlayerCamX);
        }

        float minPlayerCamY = playerPos.Y + PlayerFeetMarginWorld - halfVisH;
        float maxPlayerCamY = playerPos.Y - PlayerHeadMarginWorld + halfVisH;
        if (minPlayerCamY <= maxPlayerCamY)
        {
            targetY = Math.Clamp(targetY, minPlayerCamY, maxPlayerCamY);
        }

        Vector2 interiorTargetPos = new(targetX, targetY);
        this.Camera.Position = Vector2.Lerp(playerPos, interiorTargetPos, this.InteriorBlend);
        this.Camera.Zoom = float.Lerp(this.UserZoom, interiorTargetZoom, this.InteriorBlend);
    }
}
