using System.Runtime.CompilerServices;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Input;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.UI;
using osu.Game.Screens.Play;
using osu.Game.Screens.Play.HUD;

namespace osu.Game.Rulesets.KeyPulse;

// The ruleset selector creates icons at startup. The settings page loads lazily,
// so initialise from either entry point and subscribe once per game instance.
internal sealed partial class KeyPulseIcon : SpriteIcon
{
    internal KeyPulseIcon() => Icon = FontAwesome.Solid.Keyboard;

    [BackgroundDependencyLoader(true)]
    private void load(OsuGame? game, Storage? storage, GameHost? host, RealmKeyBindingStore? bindings)
        => KeyPulseContext.Get(game, storage, host, bindings);
}

internal sealed class KeyPulseContext
{
    private static readonly ConditionalWeakTable<OsuGame, KeyPulseContext> contexts = new();
    internal readonly Preferences Prefs;
    private ScreenStack? screens;
    private RealmKeyBindingStore? bindings;

    private KeyPulseContext(Storage? storage, GameHost? host)
        => Prefs = new Preferences(storage, host?.UpdateThread.Scheduler);

    internal static KeyPulseContext Get(OsuGame? game, Storage? storage, GameHost? host, RealmKeyBindingStore? bindings)
    {
        if (game == null) return new KeyPulseContext(null, null);
        var context = contexts.GetValue(game, _ => new KeyPulseContext(storage, host));
        host?.UpdateThread.Scheduler.Add(() =>
        {
            context.bindings ??= bindings;
            if (game.ScreenStack == null || context.screens != null) return;
            context.screens = game.ScreenStack;
            context.screens.ScreenPushed += context.screenPushed;
            Logger.Log("KeyPulse: mania HUD ready.");
        });
        return context;
    }

    private void screenPushed(IScreen? from, IScreen? to)
    {
        if (to is not Player player) return;
        player.OnLoadComplete += _ =>
        {
            if (screens?.CurrentScreen != player || !player.LoadedBeatmapSuccessfully) return;
            try
            {
                // Both the HUD and its action counters belong to this particular player.
                // They expire together on retry, song exit and transition to results.
                var mania = player.ChildrenOfType<DrawableManiaRuleset>().FirstOrDefault();
                if (mania == null || !mania.AllowGameplayOverlays) return;
                var hud = player.ChildrenOfType<HUDOverlay>().FirstOrDefault();
                if (hud == null || hud.Children.OfType<GameplayKeys>().Any()) return;

                var columns = mania.Playfield.Stages.SelectMany(s => s.Columns).ToArray();
                if (columns.Length == 0) return;
                var counters = hud.InputCountController.Triggers.OfType<KeyCounterActionTrigger<ManiaAction>>()
                                  .ToDictionary(t => t.Action);
                var inputs = new InputTrigger[columns.Length];
                var labels = new string[columns.Length];
                for (int i = 0; i < columns.Length; ++i)
                {
                    ManiaAction action = columns[i].Action.Value;
                    if (!counters.TryGetValue(action, out var input)) return;
                    inputs[i] = input;
                    string? key = bindings?.GetReadableKeyCombinationsFor(mania.Ruleset.ShortName, mania.Variant,
                                                                         (int)action).FirstOrDefault();
                    labels[i] = Compact(key, i);
                }
                hud.Add(new GameplayKeys(Prefs, player, mania, hud, columns, inputs, labels));
            }
            catch (Exception ex)
            {
                Logger.Log($"KeyPulse: HUD unavailable ({ex.GetType().Name}).");
            }
        };
    }

    internal static string Compact(string? key, int index) => key?.Trim().ToLowerInvariant() switch
    {
        null or "" => (index + 1).ToString(),
        "space" or "spacebar" or "пробел" => "Space",
        "comma" => ",",
        "period" or "full stop" => ".",
        "semicolon" => ";",
        "slash" => "/",
        "left shift" => "LSh",
        "right shift" => "RSh",
        "left control" or "left ctrl" => "LCtrl",
        "right control" or "right ctrl" => "RCtrl",
        _ => key.Length == 1 ? key.ToUpperInvariant() : key
    };
}

internal sealed partial class GameplayKeys : Container
{
    internal readonly KeyStrip Strip;
    private readonly Preferences prefs;
    private readonly Player player;
    private readonly DrawableManiaRuleset mania;
    private readonly HUDOverlay hud;
    private readonly Column[] columns;
    private readonly (float Left, float Width)[] spans;
    private readonly InputTrigger[] inputs;
    private readonly int[] lastCounts;
    private readonly PressRate rate = new();
    private double lastSongTime;
    private bool visible;

    public override bool HandlePositionalInput => false;
    public override bool HandleNonPositionalInput => false;

    internal GameplayKeys(Preferences prefs, Player player, DrawableManiaRuleset mania,
                          HUDOverlay hud, Column[] columns, InputTrigger[] inputs, string[] labels)
    {
        this.prefs = prefs;
        this.player = player;
        this.mania = mania;
        this.hud = hud;
        this.columns = columns;
        spans = new (float, float)[columns.Length];
        this.inputs = inputs;
        lastCounts = inputs.Select(t => t.ActivationCount.Value).ToArray();
        RelativeSizeAxes = Axes.Both;
        Depth = -0.5f;
        Child = Strip = new KeyStrip(labels) { Alpha = 0 };
    }

    private bool measureLanes()
    {
        if (!prefs.FollowWidths.Value || DrawHeight <= 0 || mania.Playfield.Stages.Count != 1)
            return false;
        float multiplier = 1080 / DrawHeight;
        float origin = ToLocalSpace(columns[0].ScreenSpaceDrawQuad.TopLeft).X;
        for (int i = 0; i < columns.Length; ++i)
        {
            var quad = columns[i].ScreenSpaceDrawQuad;
            float left = ToLocalSpace(quad.TopLeft).X;
            float width = (ToLocalSpace(quad.TopRight).X - left) * multiplier;
            float offset = (left - origin) * multiplier;
            // Fall back to the compact row for collapsed, mirrored or non-planar fields.
            if (!float.IsFinite(width + offset) || width < 22 || width > 400 ||
                (i > 0 && offset < spans[i - 1].Left + spans[i - 1].Width)) return false;
            spans[i] = (offset, width - 4);
        }
        return true;
    }

    protected override void Update()
    {
        base.Update();
        bool show = prefs.Enabled.Value && hud.ShowHud.Value && !mania.IsPaused.Value
                    && !player.GameplayState.HasCompleted;
        double songTime = mania.FrameStableClock.CurrentTime;
        if (show) Strip.SetLanes(measureLanes() ? spans : []);
        bool jumped = songTime < lastSongTime - 1 || songTime - lastSongTime > 500;
        lastSongTime = songTime;
        if (jumped || (visible && !show))
        {
            rate.Reset();
            foreach (var cap in Strip.Keys) cap.ClearPress();
        }
        int presses = 0;
        for (int i = 0; i < inputs.Length; ++i)
        {
            var counter = inputs[i];
            int count = counter.ActivationCount.Value;
            int delta = jumped || !visible ? 0 : Math.Max(0, count - lastCounts[i]);
            lastCounts[i] = count;
            if (!show) continue;
            presses += delta;
            Strip.Keys[i].Paint(counter.IsActive, delta > 0, Time.Current, Time.Elapsed, prefs);
        }
        visible = show;
        if (!show)
        {
            Strip.Alpha = 0;
            return;
        }
        rate.Update(Time.Current, presses);
        Strip.Place(PanelGeometry.Fit(DrawSize, inputs.Length, prefs, Strip.RowWidth), prefs, rate.Value);
    }
}
