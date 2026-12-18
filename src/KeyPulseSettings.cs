using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Platform;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Input;
using osu.Game.Overlays;
using osu.Game.Overlays.Settings;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Rulesets.KeyPulse;

internal sealed partial class KeyPulseSettings : RulesetSettingsSubsection
{
    internal KeyPulseSettings(KeyPulseRuleset ruleset) : base(ruleset) { }
    private static readonly string[] terms = ["KeyPulse", "клавиши", "нажатия", "KPS", "keys"];
    public override IEnumerable<LocalisableString> FilterTerms => terms.Select(s => (LocalisableString)s);

    [BackgroundDependencyLoader(true)]
    private void load(OsuGame? game, Storage? storage, GameHost? host, RealmKeyBindingStore? bindings)
    {
        var p = KeyPulseContext.Get(game, storage, host, bindings).Prefs;

        void toggle(string name, BindableBool setting) => Add(new SettingsItemV2(new FormCheckBox
        {
            Caption = name,
            Current = setting
        })
        { Keywords = terms });

        void slider(string name, BindableDouble setting) => Add(new SettingsItemV2(new FormSliderBar<double>
        {
            Caption = name,
            Current = setting,
            KeyboardStep = 1,
            LabelFormat = value => $"{value:0.#}%"
        })
        { Keywords = terms });

        toggle("Показывать нажатия в osu!mania", p.Enabled);
        Add(new Container
        {
            RelativeSizeAxes = Axes.X,
            Height = 239,
            Padding = SettingsPanel.CONTENT_PADDING,
            Children =
            [
                new OsuSpriteText
                {
                    Text = "Перетащи клавиши или нажми на поле",
                    Font = OsuFont.GetFont(size: 17, weight: FontWeight.Medium),
                    Colour = new Color4(224, 219, 233, 255)
                },
                new PositionEditor(p, game, bindings) { Y = 27 }
            ]
        });
        slider("Размер клавиш", p.Size);
        slider("По горизонтали", p.X);
        slider("По вертикали", p.Y);
        toggle("Ширина клавиш по дорожкам скина", p.FollowWidths);
        Add(new SettingsButtonV2
        {
            Text = "Сбросить размер и положение",
            Action = p.ResetPosition,
            Keywords = terms
        });
        slider("Непрозрачность", p.Opacity);
        toggle("Скорость нажатий в секунду (KPS)", p.ShowSpeed);
        toggle("Движение при нажатии", p.Animate);
        toggle("Подписи клавиш", p.Labels);
    }
}

internal sealed partial class PositionEditor : Container
{
    private readonly Preferences prefs;
    private readonly OsuGame? game;
    private readonly RealmKeyBindingStore? bindings;
    private Vector2 grabOffset;
    private readonly Container lanes;
    private static readonly int[] sequence = [0, 4, 2, 5, 1, 3, 6, 2];
    private static readonly (float Left, float Width)[] previewLanes =
        [(0, 79), (87, 79), (174, 79), (261, 162), (431, 79), (518, 79), (605, 79)];
    internal KeyStrip Sample { get; private set; } = null!;
    internal PanelGeometry Layout => PanelGeometry.Fit(DrawSize, 7, prefs, Sample.RowWidth);

    internal PositionEditor(Preferences prefs, OsuGame? game, RealmKeyBindingStore? bindings)
    {
        this.prefs = prefs;
        this.game = game;
        this.bindings = bindings;
        RelativeSizeAxes = Axes.X;
        Height = 200;
        Masking = true;
        CornerRadius = 9;
        Children =
        [
            new Box { RelativeSizeAxes = Axes.Both, Colour = new Color4(24, 23, 32, 255) },
            lanes = new Container
            {
                Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre, RelativeSizeAxes = Axes.Y,
                Child = new Box { RelativeSizeAxes = Axes.Both, Colour = new Color4(8, 8, 13, 255) }
            }
        ];
        for (int i = 0; i < 7; i++)
        {
            lanes.Add(new Box
            {
                RelativePositionAxes = Axes.X,
                RelativeSizeAxes = Axes.Both,
                X = previewLanes[i].Left / 684,
                Width = previewLanes[i].Width / 684,
                Colour = new Color4(248, 242, 255, (byte)(i % 2 == 0 ? 6 : 14))
            });
        }
        lanes.Add(new Box
        {
            RelativePositionAxes = Axes.Y,
            RelativeSizeAxes = Axes.X,
            Y = 0.81f,
            Height = 1.5f,
            Colour = new Color4(161, 219, 255, 166)
        });
        Add(new OsuSpriteText
        {
            Text = "7K",
            Position = new Vector2(10, 7),
            Font = OsuFont.GetFont(size: 15, weight: FontWeight.Bold),
            Colour = new Color4(169, 166, 189, 255)
        });
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();
        string[] labels = ["Z", "X", "C", "Space", "M", ",", "."];
        for (int i = 0; i < labels.Length; ++i)
        {
            var key = bindings?.GetReadableKeyCombinationsFor("mania", 7, i).FirstOrDefault();
            if (key != null) labels[i] = KeyPulseContext.Compact(key, i);
        }
        Add(Sample = new KeyStrip(labels));
    }

    protected override void Update()
    {
        base.Update();
        if (DrawWidth <= 0) return;
        var viewport = game?.DrawSize ?? new Vector2(16, 9);
        float aspect = viewport.Y > 0 ? viewport.X / viewport.Y : 16f / 9;
        Height = Math.Min(210, DrawWidth / Math.Max(0.5f, aspect));
        lanes.Width = DrawHeight * 684 / 1080;
        Sample.SetLanes(prefs.FollowWidths.Value ? previewLanes : []);
        var fit = Layout;
        Sample.Place(fit, prefs, 23.4 + 5.5 * Math.Sin(Time.Current / 670));
        int step = (int)(Time.Current / 210) % 8;
        for (int i = 0; i < Sample.Keys.Length; ++i)
        {
            bool pressed = (i == sequence[step] || (i == 3 && step % 3 == 0)) && Time.Current % 210 < 144;
            Sample.Keys[i].Paint(pressed, false, Time.Current, Time.Elapsed, prefs);
        }
    }

    protected override bool OnMouseDown(MouseDownEvent e) => e.Button == MouseButton.Left;

    protected override bool OnDragStart(DragStartEvent e)
    {
        if (e.Button != MouseButton.Left) return false;
        var fit = Layout;
        var distance = ToLocalSpace(e.ScreenSpaceMouseDownPosition) - fit.Centre;
        grabOffset = Math.Abs(distance.X) <= fit.Extent.X / 2 && Math.Abs(distance.Y) <= fit.Extent.Y / 2
            ? distance : Vector2.Zero;
        return true;
    }

    protected override void OnDrag(DragEvent e)
        => Layout.MoveTo(ToLocalSpace(e.ScreenSpaceMousePosition) - grabOffset, prefs);

    protected override bool OnClick(ClickEvent e)
    {
        if (e.Button != MouseButton.Left) return false;
        Layout.MoveTo(ToLocalSpace(e.ScreenSpaceMousePosition), prefs);
        return true;
    }
}
