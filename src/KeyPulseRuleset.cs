using osu.Framework.Graphics;
using osu.Framework.Input.Bindings;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Overlays.Settings;
using osu.Game.Rulesets.Configuration;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Beatmaps;
using osu.Game.Rulesets.Mania.Configuration;
using osu.Game.Rulesets.Mania.Difficulty;
using osu.Game.Rulesets.Mania.UI;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.UI;
using osu.Game.Scoring;
using osu.Game.Screens.Ranking.Statistics;
using osu.Game.Skinning;

namespace osu.Game.Rulesets.KeyPulse;

// lazer discovers a ruleset DLL and gives it a settings section. Its own
// playable mode is separate from the built-in mania ID and its key bindings.
public sealed class KeyPulseRuleset : Ruleset
{
    private readonly ManiaRuleset mania = new();
    public override string RulesetAPIVersionSupported => CURRENT_RULESET_API_VERSION;
    public override string Description => "KeyPulse";
    public override string ShortName => "keypulse";
    public override string PlayingVerb => "Practising";
    public override Drawable CreateIcon() => new KeyPulseIcon();
    public override RulesetSettingsSubsection CreateSettings() => new KeyPulseSettings(this);
    public override IRulesetConfigManager CreateConfig(SettingsStore? settings)
        => new ManiaRulesetConfigManager(settings, RulesetInfo);
    public override IBeatmapConverter CreateBeatmapConverter(IBeatmap beatmap)
        => new ManiaBeatmapConverter(beatmap, this);
    public override DifficultyCalculator CreateDifficultyCalculator(IWorkingBeatmap beatmap)
        => new ManiaDifficultyCalculator(RulesetInfo, beatmap);
    public override ScoreProcessor CreateScoreProcessor() => mania.CreateScoreProcessor();
    public override HealthProcessor CreateHealthProcessor(double start) => mania.CreateHealthProcessor(start);
    public override DrawableRuleset CreateDrawableRulesetWith(IBeatmap beatmap, IReadOnlyList<Mod>? mods = null)
        => new DrawableManiaRuleset(this, beatmap, mods);
    public override ISkin? CreateSkinTransformer(ISkin skin, IBeatmap beatmap) => mania.CreateSkinTransformer(skin, beatmap);
    public override IEnumerable<int> GameplayVariants => mania.GameplayVariants;
    public override IEnumerable<KeyBinding> GetDefaultKeyBindings(int variant = 0) => mania.GetDefaultKeyBindings(variant);
    public override LocalisableString GetVariantName(int variant) => mania.GetVariantName(variant);
    public override LocalisableString VariantDescription => mania.VariantDescription;
    public override int GetVariantForBeatmap(IBeatmapInfo info, IReadOnlyList<Mod>? mods = null)
        => mania.GetVariantForBeatmap(info, mods);
    public override IEnumerable<HitResult> GetValidHitResults() => mania.GetValidHitResults();
    public override LocalisableString GetDisplayNameForHitResult(HitResult result) => mania.GetDisplayNameForHitResult(result);
    public override BeatmapDifficulty GetAdjustedDisplayDifficulty(IBeatmapInfo info, IReadOnlyCollection<Mod> mods)
        => mania.GetAdjustedDisplayDifficulty(info, mods);
    public override StatisticItem[] CreateStatisticsForScore(ScoreInfo score, IBeatmap beatmap)
        => mania.CreateStatisticsForScore(score, beatmap).Where(s => s.RequiresHitEvents).ToArray();
    public override IEnumerable<Mod> GetModsFor(ModType type) => mania.GetModsFor(type);
}
