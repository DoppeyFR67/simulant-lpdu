using Simulant.Content.U6b.ActionDefs;
using Simulant.Content.U6b.Mechanics;
using Simulant.Core.Environment;
using Simulant.Simulation;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Options;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using static Simulant.Content.U6b.Scene;

namespace Simulant.Content.U6b.Presets
{
    /// <summary>从协作程序 PT 起读到双子交换形态并恢复可选中。</summary>
    [PhaseSelectionOrder(2.1)]
    internal sealed partial class P21协作程序PT : U6bPreset
    {
        public override string Name => "P2-1 Party Synergy (symbols)";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 12, 26);
        public override PhaseData Phase => Scene.P2;
        public override string Description =>
            "LPDU: T H M R on both sides. Stand exactly right yourself. Bots copy your mistakes on purpose.";
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            PriorityOption(PrioLpduSynergy, "LPDU: T1 H1 M1 R1 | T2 H2 M2 R2"),
            AutoMarkByPriorityOption(),
            EqualGroupsOption(),
            GlitchLinkDistanceOption(),
            WeaponTypeOptionM(),
            WeaponTypeOptionF()
        };

        internal const double EndAt = 34.65;
        protected override int HelperCount => 16;
        protected override string TriggernometryInitLog => "U6b:P21";

        protected override void PrepareBosses() => Scene.PrepareTwins(entrance: false);

        internal override SimPosition InitialPartyPosition(int slot) => TwinPosition(slot);

        protected override void LoadSubPresetOptions(PresetConfiguration options)
        {
            Priority = options.Read(nameof(Priority), PrioLpduSynergy);
            AutoMarkByPriority = options.Read(nameof(AutoMarkByPriority), false);
            EqualGroups = options.Read(nameof(EqualGroups), DefaultEqualGroups);
            WeaponM = WeaponTypeM.Random.ResolveRandom(Random);
            WeaponF = WeaponTypeF.Random.ResolveRandom(Random);
            LinkDistance = Glitch.Random.ResolveRandom(Random);
        }

        internal override SimTimeline BuildExercise()
        {
            return new SimTimeline()
                .At(0, () => Scene.StartP2Combat(false), "Twins targetable")
                .At(0, BuildMechanic())
                .At(EndAt, () => Scene.StartP2Combat(true), "Twins swap forms and land")
                .At(EndAt, Complete, "Party Synergy ends");
        }

        /// <summary>协作程序 PT。先躲男女分身，再以眼睛为北分散，最后以距场中 13 米的本体 M 为北击退分摊。</summary>
        internal SimTimeline BuildMechanic()
        {
            _eyeDir8 = Random.Next(8);
            _maleDir8 = Random.Next(8);
            _femaleDirN8 = Random.Next(8);
            DrawSynergy();

            var timeline = new SimTimeline();
            timeline.At(0, () => Scene.OmegaM2F.Cast(Actions.协作程序PT_M), "Party Synergy (M)");
            timeline.At(0, () => Scene.OmegaF2M.Cast(Actions.协作程序PT_F), "Party Synergy (F)");
            timeline.At(0, () => MoveAll(SynergyQueue, 3, 8.3, urgent: true), "Line up to check symbols");
            timeline.At(0.45, SpawnSynergyClones, "Spawn Party Synergy clones");
            timeline.At(6.1, StartSynergy, "Eye, glitch and the four symbol pairs");
            timeline.At(6.25, HideTwins, "Twins vanish");
            timeline.At(8.2, PlaceSynergyClones, "Place twins and clones with weapons");
            timeline.At(8.3, RevealSynergyClones, "Twins and first clones appear");
            timeline.At(11.95, CastSynergyClones, "M and F clones cast together");
            timeline.At(13.6, SpreadForEye, "Spread for Optimized Fire III");
            timeline.At(14.3, RevealMen, "Four Efficient Bladework clones appear");
            timeline.At(16.1, () => Scene.PlayMapEffect(EyeSlot, 0x80), "Optical Laser tell");
            timeline.At(16.65, HideSynergyClones, "First clones leave");
            if (!Far)
                timeline.At(17.9, MirrorPartnerForEye, "Mid glitch: mirror your partner across the eye");
            timeline.At(18.85, () => Scene.PlayMapEffect(EyeSlot, 0x1000, 1), "Optical Laser fires");
            timeline.At(18.95, () => 光学射线F.Cast(this, Scene.OpticalUnit), "Eye laser");
            timeline.At(19.9, ResolveFlames, "Optimized Fire III spread");
            Sony.AddGlitchChecks(this, timeline, 19.9, _synergyOrder, Far, "Omega Flames (spread)", AdviseSpread);
            timeline.At(20.75, AssignSpotlights, "Spotlight markers and swaps");
            timeline.At(24.95, () => Scene.PlayMapEffect(EyeSlot, 8), "Eye vanishes");
            timeline.At(27.05, () => Scene.OmegaM2F.Execute(Actions.能量放出.OnKnockback(FollowForSpotlights)), "Discharger knockback");
            timeline.At(29.1, () => ClearPriorityMarks(SynergyMarks), "Clear symbol markers");
            timeline.At(29.95, CastFiveSlashes, "Five Efficient Bladeworks");
            timeline.At(31.4, ResolveSpotlights, "Spotlight stacks");
            Sony.AddGlitchChecks(this, timeline, 31.4, _synergyOrder, Far, "Spotlight (stack)", AdviseStack);
            timeline.At(31.75, () => MoveAll(SimPosition.Ellipse(Center, 5), (33.05, 34.6), 34.75), "Back to middle after Spotlight");
            timeline.At(34.6, HideMen, "Bladework clones leave");
            BuildTwinTransformation(timeline);
            return timeline;
        }
    }
}
