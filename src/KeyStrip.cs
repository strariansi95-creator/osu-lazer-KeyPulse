using System.Globalization;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Rulesets.KeyPulse;

internal sealed partial class KeyCap : Container
{
    internal string Label { get; }
    internal bool Down { get; private set; }
    private readonly Box amber;
    private readonly OsuSpriteText caption;
    private float level;
    private double flashUntil;

    internal KeyCap(string text)
    {
        Label = text;
        Size = new Vector2(PanelGeometry.Key);
        Masking = true;
        CornerRadius = 9;
        BorderColour = new Color4(255, 206, 84, 235);
        Children =
        [
            new Box { RelativeSizeAxes = Axes.Both, Colour = new Color4(36, 36, 41, 214) },
            amber = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = new Color4(152, 100, 4, 240),
                Alpha = 0
            },
            caption = new OsuSpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Text = text,
                AllowMultiline = false,
                Font = OsuFont.GetFont(size: 32, weight: FontWeight.Medium),
                Colour = new Color4(251, 249, 246, 255)
            }
        ];
    }

    internal void Paint(bool held, bool pressed, double now, double elapsed, Preferences prefs)
    {
        // Even a down+up pair in the same update gets one visible flash.
        if (pressed) flashUntil = now + 34;
        Down = held || flashUntil > now;
        level = Down ? 1 : level * (float)Math.Exp(-Math.Max(0, elapsed) / 32);
        if (level < 0.012f) level = 0;
        Y = prefs.Animate.Value ? level * PanelGeometry.Drop : 0;
        amber.Alpha = level;
        BorderThickness = level * 2;
        caption.Alpha = prefs.Labels.Value ? 1 : 0;
        if (caption.DrawWidth > 0)
            caption.Scale = new Vector2(Math.Min(1, (Width - 6) / caption.DrawWidth));
    }

    internal void ClearPress()
    {
        Down = false;
        flashUntil = 0;
        level = 0;
    }
}

internal sealed partial class KeyStrip : Container
{
    internal KeyCap[] Keys { get; }
    internal readonly OsuSpriteText Speed;
    private readonly Container row;
    internal float RowWidth => row.Width;
    private int lastTenths = -1;

    internal KeyStrip(IEnumerable<string> names)
    {
        Keys = names.Select((text, i) => new KeyCap(text) { X = i * PanelGeometry.Pitch }).ToArray();
        row = new Container
        {
            Size = new Vector2(PanelGeometry.Width(Keys.Length), PanelGeometry.Key),
            Children = Keys
        };
        Children =
        [
            Speed = new OsuSpriteText
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Font = OsuFont.GetFont(size: 56, weight: FontWeight.Bold),
                Shadow = true,
                AllowMultiline = false
            },
            row
        ];
    }

    // Measure the actual lane rectangles, including a wide centre lane in Argon.
    // Empty spans select equally sized caps for the compact style.
    internal void SetLanes(ReadOnlySpan<(float Left, float Width)> spans)
    {
        for (int i = 0; i < Keys.Length; ++i)
        {
            var cap = Keys[i];
            var (left, width) = spans.IsEmpty ? (i * PanelGeometry.Pitch, PanelGeometry.Key) : spans[i];
            cap.X = left;
            cap.Width = width;
        }
        row.Width = Keys[^1].X + Keys[^1].Width;
    }

    internal void Place(PanelGeometry fit, Preferences p, double rate)
    {
        if (fit.Zoom <= 0) return;
        Size = fit.Extent / fit.Zoom;
        Position = fit.Position;
        Scale = new Vector2(fit.Zoom);
        Alpha = (float)(p.Opacity.Value / 100);
        float rowY = Height - PanelGeometry.Key - (p.Animate.Value ? PanelGeometry.Drop : 0);
        row.Position = new Vector2((Width - row.Width) / 2, rowY);
        Speed.Alpha = p.ShowSpeed.Value ? 1 : 0;
        int tenths = Math.Clamp((int)Math.Round(rate * 10), 0, 9999);
        if (!p.ShowSpeed.Value || tenths == lastTenths) return;
        lastTenths = tenths;
        Speed.Text = (tenths / 10.0).ToString("0.0", CultureInfo.InvariantCulture);
        Speed.Colour = temperature(tenths / 10f);
        Speed.Scale = new Vector2(Math.Min(1, Width / Math.Max(1, Speed.DrawWidth)));
    }

    private static Color4 temperature(float rate)
    {
        float warmth = Math.Clamp((rate - 10) / 13, 0, 1);
        float heat = Math.Clamp((rate - 23) / 12, 0, 1);
        return new Color4(0.52f + 0.48f * warmth, 0.97f - 0.57f * heat, 0.81f - 0.36f * warmth, 1f);
    }
}
