using Simulant.Content.U6b.ActionDefs;
using Simulant.Content.U6b.Mechanics;
using Simulant.Content.U6b.StatusDefs;
using Simulant.Core.Environment;
using Simulant.Simulation;
using Simulant.Simulation.Checks;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Runtime.PlayerActions;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Numerics;
using static Simulant.Content.U6b.Scene;
using static Simulant.Utils.Maths;

namespace Simulant.Content.U6b.Presets
{
    /// <summary>从协作程序 LB 起读到宇宙记忆结算。</summary>
    [PhaseSelectionOrder(2.2)]
    internal sealed partial class P22协作程序LB : U6bPreset
    {
        public override string Name => "P2-2 Limitless Synergy (flares)";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 12, 26);
        public override PhaseData Phase => Scene.P2;
        public override string Description => "LPDU: stack south of Omega-M, bait the arrow, then step into its hitbox. Tanks take the tethers clockwise along the wall.";
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            Choice(nameof(TetherSides), "Tank tethers", 0, "Which tank takes which Bladedance clone.",
                (0, "LPDU: T1 west, T2 east"),
                (1, "T1 north, T2 south"))
        };

        internal int TetherSides { get; set; }

        protected override void LoadSubPresetOptions(PresetConfiguration options)
            => TetherSides = options.Read(nameof(TetherSides), 0);

        protected override int HelperCount => 10;
        private const double EndAt = 44.5;

        /// <summary>保护期间每次以 F 为主目标的主动攻击都提醒，平 A 和攻击 M 时的溅射不计。</summary>
        internal override void OnPlayerAbility(PlayerActionResult result)
        {
            // 武装戍卫使 F 受到零伤害。防护程序使攻击无效，由完整阶段单独提醒。
            if (result.IsAutoAttack || result.PrimaryAttackResolution != PlayerAbilityResolution.ZeroDamage ||
                result.PrimaryAttackTarget?.Identity != Scene.OmegaM2F.Entity.Identity)
                return;

            var self = new[] { Self };
            Report(MechanicError.Rule("Optimized Passage of Arms", self, "Omega-F is protected, attack Omega-M")
                .WithAttribution(self, "you attacked the protected Omega-F"));
        }

        protected override void PrepareBosses()
            => Scene.PrepareLandedTwins(SimPosition.Ellipse(Center, 5).Sample(MovementRandom), transition: false);

        internal override SimPosition InitialPartyPosition(int slot) => ArrowBait;

        internal void Announce() => Scene.EntityManager.BattleTalk(7634, 35804, 6000, actorId: Scene.OmegaM2F.Id);

        internal override SimTimeline BuildExercise()
            => new SimTimeline()
                .At(0, () => Scene.StartP2Combat(true), "Twins targetable")
                .At(0, Announce, "Limitless Synergy dialogue")
                .At(0, BuildMechanic())
                .At(EndAt, Scene.OmegaM2F.StopCasting, "End of practice, Laser Shower cancelled")
                .At(EndAt, Complete, "Limitless Synergy ends");

        /// <summary>双子归位后 M 展翼、F 读激光骤雨。七个分身依次处理刀光剑舞、天箭、陨石、盾击与宇宙记忆。</summary>
        internal SimTimeline BuildMechanic()
        {
            var male = Scene.OmegaF2M;
            var female = Scene.OmegaM2F;
            var timeline = new SimTimeline();
            timeline.At(0, () => male.Cast(Actions.协作程序LB_M), "Limitless Synergy (M)");
            timeline.At(0, () => female.Cast(Actions.协作程序LB_F), "Limitless Synergy (F)");
            timeline.At(0, () => MoveAll(ArrowBait, (2.5, 4.3), 14.7), "Stack south of Omega-M to bait the arrow");
            timeline.At(0.1, SpawnLimitlessClones, "Spawn seven Limitless Synergy clones");
            timeline.At(8.1, RevealLimitlessClones, "North eye and five outer clones appear");
            timeline.At(8.1, () => ReturnTwin(male, Actions.双子归位M, Center), "M jumps back to the middle");
            timeline.At(8.1, () => ReturnTwin(female, Actions.双子归位F, FemaleLanding), "F jumps back north");
            timeline.At(9.2, () => male.ActorMove(male.Pos3D, 0, 90), "M turns south after landing");
            timeline.Repeat(9.2, 0.3, 4, TurnFemale, "F turns south after landing");
            timeline.At(9.9, () => female.SetStatus(Statuses.无敌_P2), "F invulnerable");
            timeline.At(10, () => male.Execute(Actions.欧米茄武装戍卫), "Optimized Passage of Arms");
            timeline.At(10, () => female.Cast(Actions.激光骤雨, heading: 0), "Laser Shower enrage cast");
            timeline.At(10.15, LinkBlades, "Bladedance tethers");
            timeline.At(10.25, () => _arrowHeading = OmegaMF.SagittariusArrow(this, _archerM, Scene.Party[Self]), "Sagittarius Arrow locks on you");
            timeline.At(10.3, () => OmegaMF.EquipShield(this, _shieldM), "Clone creates its shield");
            timeline.At(10.7, CollectBlades, "Tanks take the tethers");

            // 展翼动作与持续特效同时生效，554 指定武装戍卫的状态特效。
            timeline.At(11.4, () => male.SetModelState(31), "M spreads its wings");
            timeline.At(11.4, () => male.SetStatus(Statuses.武装戍卫, 554, male), "M Passage of Arms effect");
            timeline.At(14.15, MoveBlades, "Tanks pull the tethers clockwise along the wall");
            timeline.At(14.7, AvoidArrow, "Group steps into the hitbox, out of the arrow and both cones");
            timeline.At(18.85, BaitShield, "Bait Beyond Defense, group to the middle");

            timeline.At(23.55, () => DismissClones(2.2, _bladeF, _bladeM), "Bladedance clones leave");
            timeline.At(24.15, () => OmegaMF.Meteors(this, _meteorF), "Prey and meteor markers on three players");
            timeline.At(24.45, () => OmegaMF.ShieldCombo(this, _shieldM, AllSlots, ResolveShield), "Beyond Defense cast");
            timeline.At(28.55, () => DismissClones(2.35, _archerM), "Arrow clone leaves");
            timeline.At(31.1, RevealMemory, "Cosmo Memory clones appear");
            // Behind Omega-M's shield, in reach of both Omegas.
            timeline.At(33.05, () => MoveAll(SimPosition.Ellipse(Center - new Vector2(0, 4), 2.5f), (34.5, 36.5), 43), "Behind Omega-M for Cosmo Memory");

            timeline.At(35.8, () => DismissClones(2.35, _shieldM), "Beyond Defense clone leaves");
            timeline.At(36.2, () => OmegaMF.CosmoMemory(this, _memoryF, _memoryM), "Cosmo Memory eye glows");
            timeline.At(37.4, () => DismissClones(2.35, _meteorF), "Meteor clone leaves");
            timeline.At(44.4, () => DismissClones(2.2, _memoryF, _memoryM), "Cosmo Memory clones leave");
            return timeline;
        }

        private static readonly Vector2 FemaleLanding = new Vector2(100, 90);

        /// <summary>归位动作朝向落点，先原地转身，0.8 秒后仍保持跳跃方向落地。</summary>
        private void ReturnTwin(SimActor twin, ActionDef action, Vector2 destination)
        {
            twin.FollowTopEnmity = EnmityFollowMode.Disabled;
            var heading = (float)twin.JudgementPosition.HeadingTo(destination);
            var landing = new Vector3(destination, 0);
            twin.ExecuteAt(action, landing, heading, hits: new[] { twin });
            Scheduler.ScheduleRelativeToNode(0.1, () => twin.ActorMove(twin.Pos3D, heading, 90), "Twins turn to their landing spots");
            Scheduler.ScheduleRelativeToNode(0.8, () => FinishJump(twin, destination, heading), "Twins land");
        }

        private void TurnFemale(int step)
        {
            // F 从北经西转向南，每次最多转过 75°。最后一次转向前起读激光骤雨。
            var heading = (float)Math.Min(0, -170 + 75 * step).Deg();
            Scene.OmegaM2F.ActorMove(new Vector3(FemaleLanding, 0), heading, 90);
        }
    }
}
