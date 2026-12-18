using osuTK;

namespace osu.Game.Rulesets.KeyPulse;

// All measurements use a 1080-unit reference height. Both the settings editor
// and the live HUD use this exact transform, including space for key travel.
internal readonly record struct PanelGeometry(Vector2 Position, Vector2 Extent, Vector2 Travel, float Zoom)
{
    internal const float Key = 70;
    internal const float Pitch = 78;
    internal const float Drop = 27;
    internal Vector2 Centre => Position + Extent / 2;

    internal static float Width(int lanes) => (lanes - 1) * Pitch + Key;

    internal static PanelGeometry Fit(Vector2 area, int lanes, Preferences p, float? laneWidth = null)
    {
        float width = Math.Max(laneWidth ?? Width(lanes), p.ShowSpeed.Value ? 130 : 0);
        // The default skin needs more space around its judgement line.
        float header = p.FollowWidths.Value ? 168 : 98;
        float height = Key + (p.ShowSpeed.Value ? header : 0) + (p.Animate.Value ? Drop : 0);
        var needed = new Vector2(width, height);
        float zoom = Math.Min(area.Y / 1080 * (float)(p.Size.Value / 100),
                              Math.Min(area.X / width, area.Y / height));
        var extent = needed * zoom;
        var travel = new Vector2(Math.Max(0, area.X - extent.X), Math.Max(0, area.Y - extent.Y));
        return new PanelGeometry(new Vector2(travel.X * (float)(p.X.Value / 100),
                                             travel.Y * (float)(p.Y.Value / 100)), extent, travel, zoom);
    }

    internal void MoveTo(Vector2 centre, Preferences p)
    {
        var topLeft = centre - Extent / 2;
        if (Travel.X > 0.01f) p.X.Value = Math.Clamp(100 * topLeft.X / Travel.X, 0, 100);
        if (Travel.Y > 0.01f) p.Y.Value = Math.Clamp(100 * topLeft.Y / Travel.Y, 0, 100);
    }
}

// One second of anonymous, aggregated counts. A chord contributes its full
// number of presses. Releases and frames spent holding a note do not count.
internal sealed class PressRate
{
    private readonly Queue<(double Time, int Count)> window = new();
    private double previous;
    private int total;
    internal double Value { get; private set; }

    internal void Reset()
    {
        previous = 0;
        total = 0;
        Value = 0;
        window.Clear();
    }

    internal void Update(double now, int presses)
    {
        if (now < previous || now - previous > 1200) Reset();
        double elapsed = Math.Clamp(now - previous, 0, 100);
        previous = now;
        while (window.TryPeek(out var oldest) && now - oldest.Time >= 1000)
            total -= window.Dequeue().Count;
        if (presses > 0)
        {
            window.Enqueue((now, presses));
            total += presses;
        }
        Value += (total - Value) * (1 - Math.Exp(-elapsed / 85));
        if (total == 0 && Value < 0.05) Value = 0;
    }
}
