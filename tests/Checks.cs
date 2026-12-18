using osu.Framework.Graphics;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Input.States;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Input.Bindings;
using osu.Game.Online.API;
using osu.Game.Rulesets.KeyPulse;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Screens.Menu;
using osu.Game.Tests.Beatmaps;
using osu.Game.Tests.Visual;
using osuTK;
using osuTK.Input;

internal static class Checks
{
    internal static void Require(bool ok, string detail)
    {
        if (!ok) throw new Exception(detail);
    }

    internal static Beatmap MakeMap(int count)
    {
        var info = new BeatmapInfo(new ManiaRuleset().RulesetInfo)
        {
            Hash = $"test{count}",
            DifficultyName = $"{count}K",
            BeatmapSet = new BeatmapSetInfo()
        };
        info.Difficulty.CircleSize = count;
        info.BeatmapSet.Beatmaps.Add(info);
        var map = new Beatmap { BeatmapInfo = info };
        // Use positioned objects so the seasonal menu can also read the map.
        // The mania converter treats a timed object as a hold in this lane.
        Vector2 position(int lane) => new((lane + 0.5f) * 512 / count, 192);
        map.HitObjects.Add(new Spinner { Position = position(count / 2), StartTime = 1000, Duration = 800 });
        map.HitObjects.Add(new HitCircle { Position = position(0), StartTime = 1000 });
        for (int i = 0; i < 90; ++i)
            map.HitObjects.Add(new HitCircle { Position = position(i % count), StartTime = 1900 + i * 95 });
        return map;
    }

    internal static int Run(string isolated, string[] args)
    {
        var rule = new KeyPulseRuleset();
        Require(rule.RulesetInfo.OnlineID < 0 && rule.ShortName == "keypulse", "independent ruleset");
        var prefs = new Preferences(null);
        foreach (var size in new[] { new Vector2(1920, 1080), new Vector2(3440, 1440),
                                     new Vector2(720, 1280), new Vector2(320, 180) })
            foreach (int n in new[] { 1, 4, 6, 7, 9, 10, 14, 18, 20 })
                foreach (int scale in new[] { 25, 100, 300 })
                    foreach (int corner in new[] { 0, 50, 100 })
                    {
                        prefs.Size.Value = scale;
                        prefs.X.Value = prefs.Y.Value = corner;
                        var fit = PanelGeometry.Fit(size, n, prefs);
                        Require(fit.Position.X >= 0 && fit.Position.Y >= 0 && fit.Zoom > 0 &&
                                fit.Position.X + fit.Extent.X <= size.X + .01 &&
                                fit.Position.Y + fit.Extent.Y <= size.Y + .01, "layout outside viewport");
                    }
        prefs.ResetPosition();
        var area = new Vector2(1600, 900);
        var target = new Vector2(450, 490);
        PanelGeometry.Fit(area, 7, prefs).MoveTo(target, prefs);
        Require((PanelGeometry.Fit(area, 7, prefs).Centre - target).Length < 1, "drag mapping");
        prefs.ResetPosition();
        Require(prefs.Size.Value == 100 && prefs.Y.Value == 97 && prefs.X.Value == 50, "reset");
        var speed = new PressRate();
        for (int t = 0; t < 3000; t += 10) speed.Update(t, t % 100 == 0 ? 2 : 0);
        Require(Math.Abs(speed.Value - 20) < .02, "2-key chords");
        for (int t = 3000; t < 4900; t += 10) speed.Update(t, 0);
        Require(speed.Value == 0, "holding and releasing");
        speed.Update(5000, 15);
        speed.Update(1000, 0);
        Require(speed.Value == 0, "rewind");
        Console.WriteLine("PASS  bounds, drag, reset, rolling KPS, chords, holds, rewind");

        if (args.Contains("host"))
        {
            using var host = new HeadlessGameHost("keypulse-test-" + Guid.NewGuid().ToString("N"));
            var game = new Trial(new NativeStorage(isolated));
            host.Run(game);
            Require(game.Passed, "in-game lifecycle");
        }
        return 0;
    }
}

internal sealed partial class Trial : OsuGameTestScene.TestOsuGame
{
    internal bool Passed;
    private double start;
    private int stage;
    private TestPlayer player = null!;
    private GameplayKeys layer = null!;
    private Preferences prefs = null!;
    private bool chord;
    private bool held;
    private bool released;
    private bool speed;

    internal Trial(Storage storage) : base(storage, new DummyAPIAccess(), []) { }

    protected override void LoadComplete()
    {
        base.LoadComplete();
        start = Time.Current;
        Console.WriteLine("Loaded " + string.Join(",", RulesetStore.AvailableRulesets.Select(x => x.ShortName)));
        Checks.Require(RulesetStore.GetRuleset("keypulse")?.Available == true, "discovery");
    }

    private void enter(int count)
    {
        Ruleset.Value = RulesetStore.GetRuleset("mania")!;
        Beatmap.Value = new TestWorkingBeatmap(Checks.MakeMap(count), null, Audio);
        SelectedMods.Value = [new ManiaModAutoplay()];
        ScreenStack.Push(player = new TestPlayer(false, false));
    }

    protected override void Update()
    {
        base.Update();
        if (stage == 99) return;
        if (Time.Current - start > 43000)
        {
            Console.WriteLine($"TIMEOUT stage={stage} screen={ScreenStack.CurrentScreen} chord={chord} hold={held} release={released} rate={speed}");
            stage = 99;
            Host.Exit();
            return;
        }
        switch (stage)
        {
            case 0 when ScreenStack.CurrentScreen is MainMenu { IsLoaded: true } && Settings?.IsLoaded == true:
                // This is a throwaway test database created by Boot, never a game profile.
                Realm.Write(r =>
                {
                    var first = r.All<RealmKeyBinding>().First(k => k.RulesetName == "mania" &&
                                                                    k.Variant == 7 && k.ActionInt == 0);
                    first.KeyCombination = new KeyCombination(InputKey.Z);
                });
                enter(7);
                stage = 1;
                break;
            case 1 when player.IsLoaded && player.LoadedBeatmapSuccessfully:
                layer = player.HUDOverlay.Children.OfType<GameplayKeys>().Single();
                var keys = layer.Strip.Keys;
                Console.WriteLine("7K  " + string.Join(" ", keys.Select(k => k.Label)));
                Checks.Require(keys.Length == 7 && keys[0].Label == "Z" && keys[3].Label == "Space", "7K bindings");
                Checks.Require(!layer.HandlePositionalInput && !layer.HandleNonPositionalInput, "passive HUD");
                stage = 2;
                break;
            case 2:
                var strip = layer.Strip;
                chord |= strip.Keys[0].Down && strip.Keys[3].Down;
                held |= chord && !strip.Keys[0].Down && strip.Keys[3].Down && strip.Keys[3].Y > 0;
                released |= held && !strip.Keys[3].Down;
                speed |= strip.Speed.Alpha > 0 && strip.Speed.Text.ToString() is not ("" or "0.0");
                if (!(chord && held && released && speed && player.ScoreProcessor.HitEvents.Count >= 9)) break;
                Checks.Require(strip.Alpha > 0 && strip.DrawWidth > 0, "visible strip");
                Checks.Require(strip.Keys[3].Width > strip.Keys[0].Width * 1.8f, "skin lane widths");
                Console.WriteLine($"PASS  HUD before settings, live 7K, chord, LN, release, KPS {strip.Speed.Text}");
                player.GameplayClockContainer.Stop();
                stage = 3;
                break;
            case 3 when layer.Strip.Alpha == 0:
                player.GameplayClockContainer.Start();
                stage = 4;
                break;
            case 4 when layer.Strip.Alpha > 0:
                Console.WriteLine("PASS  pause, resume");
                ScreenStack.Exit();
                stage = 5;
                break;
            case 5 when ScreenStack.CurrentScreen is MainMenu && !this.ChildrenOfType<GameplayKeys>().Any():
                Settings!.Show();
                stage = 6;
                break;
            case 6 when this.ChildrenOfType<PositionEditor>().FirstOrDefault() is { IsLoaded: true, DrawWidth: > 0 } editor:
                prefs = KeyPulseContext.Get(this, Storage, Host, null).Prefs;
                var panel = this.ChildrenOfType<KeyPulseSettings>().Single();
                var sliders = panel.ChildrenOfType<FormSliderBar<double>>().ToArray();
                Checks.Require(sliders.Length == 4 && editor.Sample.Keys.Length == 7, "preview and sliders");
                sliders[0].Current.Value = 155;
                var input = new InputState();
                var grab = editor.ToScreenSpace(editor.Layout.Centre);
                input.Mouse.Position = grab;
                Checks.Require(editor.TriggerEvent(new DragStartEvent(input, MouseButton.Left, grab)), "begin drag");
                input.Mouse.Position = editor.ToScreenSpace(Vector2.Zero);
                editor.TriggerEvent(new DragEvent(input, MouseButton.Left, grab, grab));
                Checks.Require(prefs.X.Value == 0 && prefs.Y.Value == 0 && prefs.Size.Value == 155, "live preview");
                sliders[1].Current.Value = 23;
                sliders[2].Current.Value = 61;
                prefs.ShowSpeed.Value = false;
                prefs.FollowWidths.Value = false;
                stage = 7;
                break;
            case 7 when Storage.Exists(Preferences.Path):
                var saved = new Preferences(Storage);
                Checks.Require(saved.Size.Value == 155 && saved.X.Value == 23 && saved.Y.Value == 61 &&
                               !saved.ShowSpeed.Value && !saved.FollowWidths.Value, "save and restore");
                Console.WriteLine("PASS  cleanup, native settings, preview, move, scale, persistence");
                Settings!.Hide();
                stage = 8;
                Scheduler.AddDelayed(() => { enter(4); stage = 9; }, 550);
                break;
            case 9 when player.IsLoaded && player.LoadedBeatmapSuccessfully && player.ScoreProcessor.HitEvents.Count > 3:
                layer = player.HUDOverlay.Children.OfType<GameplayKeys>().Single();
                var fit = PanelGeometry.Fit(layer.DrawSize, 4, prefs);
                Checks.Require(layer.Strip.Keys.Length == 4 && layer.Strip.Speed.Alpha == 0 &&
                               (layer.Strip.Position - fit.Position).Length < 1 &&
                               Math.Abs(layer.Strip.Scale.X - fit.Zoom) < .01, "4K placement");
                prefs.Enabled.Value = false;
                stage = 10;
                break;
            case 10 when layer.Strip.Alpha == 0:
                Console.WriteLine("PASS  4K, applied position and scale, optional KPS, off switch");
                Passed = true;
                stage = 99;
                Host.Exit();
                break;
        }
    }
}
