using System.Text.Json;
using osu.Framework.Bindables;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Framework.Threading;

namespace osu.Game.Rulesets.KeyPulse;

internal sealed class Preferences
{
    internal const string Path = "rulesets/KeyPulse.json";
    internal readonly BindableBool Enabled = new(true);
    internal readonly BindableBool ShowSpeed = new(true);
    internal readonly BindableBool Animate = new(true);
    internal readonly BindableBool Labels = new(true);
    internal readonly BindableBool FollowWidths = new(true);
    internal readonly BindableDouble Size = percent(100, 25, 300);
    internal readonly BindableDouble X = percent(50, 0, 100, 0.1);
    internal readonly BindableDouble Y = percent(97, 0, 100, 0.1);
    internal readonly BindableDouble Opacity = percent(100, 15, 100);

    private static BindableDouble percent(double initial, double min, double max, double step = 1) =>
        new(initial) { MinValue = min, MaxValue = max, Precision = step };

    // Persist only visual preferences. No bindings, key history, maps or account data.
    private sealed record Values(bool Enabled = true, bool ShowSpeed = true, bool Animate = true,
        bool Labels = true, double Size = 100, double X = 50, double Y = 97, double Opacity = 100,
        bool FollowWidths = true);

    internal Preferences(Storage? storage, Scheduler? scheduler = null)
    {
        if (storage == null) return;
        try
        {
            if (storage.Exists(Path))
            {
                using var input = storage.GetStream(Path);
                if (JsonSerializer.Deserialize<Values>(input) is { } v)
                {
                    Enabled.Value = v.Enabled;
                    ShowSpeed.Value = v.ShowSpeed;
                    Animate.Value = v.Animate;
                    Labels.Value = v.Labels;
                    FollowWidths.Value = v.FollowWidths;
                    Size.Value = v.Size;
                    X.Value = v.X;
                    Y.Value = v.Y;
                    Opacity.Value = v.Opacity;
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Log($"KeyPulse: could not read preferences ({ex.GetType().Name}).");
        }

        ScheduledDelegate? pending = null;
        void save()
        {
            pending = null;
            try
            {
                using var output = storage.GetStream(Path, FileAccess.Write, FileMode.Create);
                JsonSerializer.Serialize(output, new Values(Enabled.Value, ShowSpeed.Value, Animate.Value,
                    Labels.Value, Size.Value, X.Value, Y.Value, Opacity.Value, FollowWidths.Value));
            }
            catch (Exception ex)
            {
                Logger.Log($"KeyPulse: could not save preferences ({ex.GetType().Name}).");
            }
        }

        // Coalesce slider and drag updates into at most one write per 150 ms.
        void requestSave()
        {
            if (scheduler == null) save();
            else pending ??= scheduler.AddDelayed(save, 150);
        }
        foreach (var toggle in new[] { Enabled, ShowSpeed, Animate, Labels, FollowWidths })
            toggle.ValueChanged += _ => requestSave();
        foreach (var number in new[] { Size, X, Y, Opacity })
            number.ValueChanged += _ => requestSave();
    }

    internal void ResetPosition()
    {
        X.SetDefault();
        Y.SetDefault();
        Size.SetDefault();
    }
}
