namespace Mtf.Games.F1;

/// <summary>
/// The shape of a formula car as boxes in its own space: lateral position from its left side (0 to the car width),
/// depth from its rear (0 to the car length) and height above the road.
/// Both cameras draw the cars from these boxes.
/// </summary>
internal static class F1CarModel
{
    internal enum Paint
    {
        Body,
        BodyDark,
        Tire,
        Carbon,
        Light,
        Helmet
    }

    /// <summary>
    /// A box of the car. A <see cref="Paint.Helmet"/> part is drawn as a ball inside its box.
    /// </summary>
    internal readonly record struct Part(
        float Left,
        float Right,
        float Rear,
        float Front,
        float Bottom,
        float Top,
        Paint Paint,
        bool Steers = false);

    /// <summary>
    /// The parts in the order the chase camera paints them: what is further or lower first.
    /// </summary>
    internal static readonly Part[] Parts =
    [
        // Front wing and front wheels
        new(0.2f, 7.8f, 2.72f, 3.0f, 0.15f, 0.55f, Paint.BodyDark),
        new(0.2f, 0.6f, 2.6f, 3.0f, 0.15f, 1.0f, Paint.Carbon),
        new(7.4f, 7.8f, 2.6f, 3.0f, 0.15f, 1.0f, Paint.Carbon),
        new(1.5f, 3.4f, 2.22f, 2.34f, 1.05f, 1.25f, Paint.Carbon),
        new(4.6f, 6.5f, 2.22f, 2.34f, 1.05f, 1.25f, Paint.Carbon),
        new(0.0f, 1.5f, 2.0f, 2.58f, 0f, 2.3f, Paint.Tire, Steers: true),
        new(6.5f, 8.0f, 2.0f, 2.58f, 0f, 2.3f, Paint.Tire, Steers: true),

        // Nose, chassis, sidepods, cockpit, driver and airbox
        new(3.35f, 4.65f, 1.6f, 2.78f, 0.45f, 1.15f, Paint.Body, Steers: true),
        new(2.7f, 5.3f, 0.45f, 1.65f, 0.4f, 1.9f, Paint.Body),
        new(1.7f, 6.3f, 0.5f, 1.25f, 0.35f, 1.4f, Paint.BodyDark),
        new(3.3f, 4.7f, 1.0f, 1.6f, 1.9f, 1.98f, Paint.Carbon),
        new(3.36f, 4.64f, 1.1f, 1.5f, 2.1f, 3.4f, Paint.Helmet),
        new(3.4f, 4.6f, 0.45f, 0.95f, 1.9f, 2.5f, Paint.Body),

        // Rear wheels, diffuser, rain light and rear wing
        new(0.0f, 1.85f, 0.08f, 0.8f, 0f, 2.7f, Paint.Tire),
        new(6.15f, 8.0f, 0.08f, 0.8f, 0f, 2.7f, Paint.Tire),
        new(2.2f, 5.8f, 0f, 0.3f, 0.15f, 0.9f, Paint.Carbon),
        new(3.65f, 4.35f, -0.02f, 0.05f, 0.4f, 0.8f, Paint.Light),
        new(3.75f, 4.25f, 0.12f, 0.35f, 0.9f, 3.05f, Paint.Carbon),
        new(1.4f, 6.6f, 0.02f, 0.4f, 3.05f, 3.42f, Paint.Carbon),
        new(1.4f, 6.6f, 0.05f, 0.32f, 3.45f, 3.72f, Paint.Body),
        new(1.4f, 1.8f, 0f, 0.42f, 1.4f, 3.75f, Paint.Body),
        new(6.2f, 6.6f, 0f, 0.42f, 1.4f, 3.75f, Paint.Body)
    ];

    /// <summary>
    /// The parts in the order the top-down camera paints them: the lower first.
    /// </summary>
    internal static readonly Part[] TopDownParts = [.. Parts.Where(part => part.Paint != Paint.Light).OrderBy(part => part.Top)];
}
