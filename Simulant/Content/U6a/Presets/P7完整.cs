using Simulant.Content.U6a.EntityDefs;
using Simulant.Content.U6a.ActionDefs;
using Simulant.Core;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Runtime;
using Simulant.Simulation;
using Simulant.Simulation.Checks;
using Simulant.Simulation.Options;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static Simulant.Utils.Maths;

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(7.9)]
    internal sealed class P7完整 : U6aPreset
    {
        public override string Name => "P7 full phase";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 12, 21);
        public override string Description => "All P7 mechanics in a row.";
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            Choice(nameof(BaitOrder), "Trinity bait order", TrinityOrder.MeleeRangedHealers,
                (TrinityOrder.MeleeRangedHealers, "M1 M2 - R1 R2 - H1 H2"),
                (TrinityOrder.HealersMeleeRanged, "H1 H2 - M1 M2 - R1 R2"),
                (TrinityOrder.MeleeRanged, "M1 M2 - R1 R2 only")),
            Choice(nameof(TowerOrder), "Tower split per set", BackTower.MT,
                "If the last two sets are 1/1/6, the tanks take turns using invuln alone in the back tower, in the order you pick.",
                (BackTower.MT, "3/3/2, then 1/1/6 twice (T1 invulns first)"),
                (BackTower.ST, "3/3/2, then 1/1/6 twice (T2 invulns first)"),
                (BackTower.Shared, "3/3/2 every time")),
            new CheckBoxOption(nameof(SkipTransition), "Skip the P6 transition", true, "On: starts just before Alternative End. Off: plays the whole transition.\n(Alternative End has to stay as the start of the timeline.)"),
            new CheckBoxOption(nameof(PlayEnrage), "Play until enrage", false)
        };

        private const uint TotemItemId = 36810;

        // 本体血量曲线以异史终结结算为零点。
        private static readonly SimHpTrack HpTrack = new SimHpTrack(
            (0, Npcs.龙威骑神托尔丹.MaxHp), (9.970, 12175509), (21.977, 11321577), (33.991, 10623101),
            (46.029, 10061470), (58.155, 9390511), (70.181, 8935917), (82.256, 7953291),
            (94.281, 6728817), (106.391, 6166753), (118.752, 5671416), (130.877, 5101518),
            (143.000, 4522207), (155.104, 3954732), (167.116, 3351555), (179.289, 2715641),
            (191.332, 2191144), (203.357, 1213326), (215.450, 373061), (222.554, 8005));

        public TrinityOrder BaitOrder { get; set; }
        public BackTower TowerOrder { get; set; }
        public bool SkipTransition { get; set; } = true;
        public bool PlayEnrage { get; set; }

        private static readonly Vector2 InitialBossPosition = Center + new Vector2(0, -12);

        protected override (int MT, int ST) InitialTankEnmity => (99, 100);
        protected override double StartDelay => SkipTransition ? base.StartDelay : 26.690;
        protected override int HelperCount => 12;

        // 以异史终结为零点，两条转场动作同时起播。
        private const double TransitionStart = -24.738;
        private const ushort ThordanP7Timeline = 0x11DD;
        private const ushort PreviousThordanTimeline = 0x11DE;

        protected override void OnStart()
        {
            var previous = Scene.PrepareThordanTransition(InitialBossPosition);
            if (!SkipTransition)
                SetEnvironment(Scene.P6);
            var eyes = SkipTransition ? default : Scene.PrepareDragonEyes();
            PreparePhase(π, BeginTransition);

            void BeginTransition()
            {
                if (SkipTransition)
                {
                    // 在旧形态第 725 帧和新形态第 738 帧的斩击特效之前接入。
                    var startFrame = (float)((Elapsed - TransitionStart) * 30);
                    Scene.ThordanP7.PlayTimelineFromFrame(ThordanP7Timeline, startFrame);
                    previous.PlayTimelineFromFrame(PreviousThordanTimeline, startFrame);
                }
                else
                {
                    MoveAll(slot => Scene.Party[slot].Pos, Elapsed, 0, urgent: true);
                    PlayTransition(previous, eyes.Alphinaud, eyes.Estinien, eyes.LeftEye, eyes.RightEye);
                }
                ScheduleAtOrNow(-1.166, () => SetBgm(1), "Music stops before Alternative End");
                ScheduleAtOrNow(6.192, previous.Despawn, "King Thordan leaves");
            }
        }

        private void PlayTransition(SimActor previous, SimActor alphinaud, SimActor estinien, SimActor leftEye, SimActor rightEye)
        {
            leftEye.TetherTo(estinien, 0xB2);
            rightEye.TetherTo(estinien, 0xB3);
            alphinaud.BeginCast(Actions.阿尔菲诺_龙眼, target: leftEye, omenPosition: leftEye.Pos3D);
            ScheduleAtOrNow(TransitionStart, () =>
            {
                // 双人动作由客户端同时起播，不额外生成两条单人动作日志。
                Scene.ThordanP7.Entity.PlayBlendTimeline(ThordanP7Timeline);
                previous.Entity.PlayBlendTimeline(PreviousThordanTimeline);
                alphinaud.Execute(Actions.阿尔菲诺_龙眼, leftEye);
            }, "King Thordan starts the transition");
            ScheduleAtOrNow(-22.418, () => alphinaud.FaceNetwork(-157.6f.Deg()), "Alphinaud turns");
            ScheduleAtOrNow(-22.136, () => alphinaud.FaceNetwork(-138.8f.Deg()), "Alphinaud faces King Thordan");
            ScheduleAtOrNow(-21.635, () => previous.BattleTalk(0x7F67, 4000), "BattleTalk King Thordan: Hahahaha! By the power of mine enemy's eyes, I am become a god eternal!");
            ScheduleAtOrNow(-19.616, () => alphinaud.NpcYell(0x3513), "NpcYell Alphinaud: Thordan!? Seven hells, he cannot mean to─!");
            ScheduleAtOrNow(-19.432, () => alphinaud.PlayTimeline(0x296A), "Alphinaud transition motion");
            ScheduleAtOrNow(-15.828, () =>
            {
                SetWeather(Scene.P6转场.Weather, 3);
                alphinaud.SetModelState(Npcs.阿尔菲诺受冲击);
                estinien.SetModelState(Npcs.埃斯蒂尼安受冲击);
            }, "Transition weather before Shockwave");
            ScheduleAtOrNow(-15.729, () =>
            {
                Scene.NextDummy(InitialBossPosition).Execute(Actions.冲击波);
                estinien.PlayTimeline(0x290C);
                alphinaud.PlayTimeline(0x22FC);
            }, "Shockwave");
            AbsorbEyes(previous, leftEye, rightEye);
            ScheduleAtOrNow(-14.261, () => alphinaud.NpcYell(0x3517), "NpcYell Alphinaud: Will there never be peace between man and dragon...?");
            ScheduleAtOrNow(-12.179, () =>
            {
                alphinaud.Entity.PlayBlendTimeline(0x1E42);
                estinien.Entity.PlayBlendTimeline(0x1E39);
            }, "Alphinaud and Estinien transition motion");
            ScheduleAtOrNow(-10.146, () => alphinaud.NpcYell(0x351D), "NpcYell Alphinaud: We must see Estinien to safety!");
            ScheduleAtOrNow(0.932, () => SetWeather(Phase.Weather, 0), "P7 weather");
            ScheduleAtOrNow(2.168, alphinaud.Despawn, "Alphinaud leaves");
            ScheduleAtOrNow(2.168, estinien.Despawn, "Estinien leaves");
        }

        private void AbsorbEyes(SimActor previous, SimActor leftEye, SimActor rightEye)
        {
            ScheduleAtOrNow(-15.462, () =>
            {
                Scene.EntityManager.SpawnNetworkBNpc(Npcs.龙眼_转场.At(new Vector2(104, 122), πf),
                    eye => Absorb(eye, Actions.龙眼吸收_第二颗, πf, -13.645, -10.063, -9.028));
                Scene.EntityManager.SpawnNetworkBNpc(Npcs.龙眼_转场.At(new Vector2(105, 120.5f), πf),
                    eye => Absorb(eye, Actions.龙眼吸收_第一颗, πf, -13.729, -10.329, -9.028));
            }, "Eyes appear in the south");
            ScheduleAtOrNow(-15.012, () => leftEye.FaceNetwork(-64.4f.Deg()), "Left eye turns");
            ScheduleAtOrNow(-15.012, () => rightEye.FaceNetwork(64.1f.Deg()), "Right eye turns");
            ScheduleAtOrNow(-14.095, () => leftEye.FaceNetwork(-96.8f.Deg()), "Left eye turns to King Thordan");
            ScheduleAtOrNow(-14.012, () => leftEye.CancelTether(), "Left eye tether ends");
            ScheduleAtOrNow(-13.828, () => rightEye.FaceNetwork(127.5f.Deg()), "Right eye turns to King Thordan");
            ScheduleAtOrNow(-13.729, () => rightEye.CancelTether(), "Right eye tether ends");
            ScheduleAtOrNow(-13.729, () => leftEye.FaceNetwork(-140.2f.Deg()), "Left eye faces King Thordan");
            ScheduleAtOrNow(-13.545, () => rightEye.FaceNetwork(140.2f.Deg()), "Right eye faces King Thordan");
            Absorb(leftEye, Actions.邪龙之眼吸收, -140.2f.Deg(), -13.929, -10.945, -9.862);
            Absorb(rightEye, Actions.邪龙之眼吸收, 140.2f.Deg(), -13.729, -10.713, -9.411);

            void Absorb(SimActor eye, ActionDef action, float heading, double hit, double fade, double exit)
            {
                ScheduleAtOrNow(hit, () => eye.Execute(action, previous, heading), "King Thordan absorbs the eyes");
                ScheduleAtOrNow(fade, () => eye.ActorControl(ActorControlCategory.ActorVisualControl, eye.Id, 1, 0, 100), "Eyes fade out");
                ScheduleAtOrNow(exit, eye.Despawn, "Eyes leave");
            }
        }

        private BackTower TowerForRound(int occurrence)
        {
            if (occurrence == 1 || TowerOrder == BackTower.Shared)
                return BackTower.Shared;
            if (occurrence == 2)
                return TowerOrder;
            return TowerOrder == BackTower.MT ? BackTower.ST : BackTower.MT;
        }

        protected override SimTimeline BuildExercise()
        {
            var timeline = new SimTimeline();
            if (!PlayEnrage)
                timeline.At(0, () => HpTrack.Play(Scene.ThordanP7, Origin), "Boss HP replay");

            timeline.At(0, () => Scene.NextDummy(InitialBossPosition).Execute(Actions.异史终结), "Alternative End");
            // 0x11DD 在第 820 帧隐去本体，第 860 帧继续播放碎屏特效。回中时保留动作自身的显隐。
            timeline.At(4.939, () => Scene.ThordanP7.ActorSetPos(new Vector3(Center, 0), 0), "Dragon-king Thordan to the middle");
            timeline.At(5.991, () => Scene.EntityManager.BattleTalk(0x118E, 0x7F72, 5000, style: 7), "BattleTalk Wandering Minstrel: Thus did a dreadful new divinity arise─one endowed with the nigh-irrepressible life force of two great wyrms...");
            const double targetableAt = 8.992;
            timeline.At(targetableAt, () => Scene.ThordanP7.SetTargetable(true), "Dragon-king Thordan targetable");
            timeline.At(9.074, () => Scene.ThordanP7.PlayTimeline(0x1E43), "Phase opening motion");
            if (PlayerSlot != Role8.MT)
                timeline.At(targetableAt + 1, () => Scene.MT.Provoke(Scene.ThordanP7), "T1 provokes at the start");
            timeline.At(12.059, () => SetBgm(Phase.BGM), "P7 battle music");
            timeline.At(13.208, () => Scene.ThordanP7.BattleTalk(0x7F69, 4000), "BattleTalk Dragon-king Thordan: O Ascalon! Purge the tainted with the light of sorrow immeasurable!");
            timeline.At(34.321, () => Scene.ThordanP7.BattleTalk(0x7F6A, 4000), "BattleTalk Dragon-king Thordan: O Ascalon! Consign the wicked with the light of rancor unquenchable!");
            timeline.At(58.865, () => Scene.ThordanP7.BattleTalk(0x7F6B, 4000), "BattleTalk Dragon-king Thordan: O Ascalon! Scorch the earth with the light of regret unfathomable!");
            timeline.At(219.727, () => Scene.ThordanP7.BattleTalk(0x7F6C, 4000), "BattleTalk Dragon-king Thordan: Your time is come! Eyes of mine enemy, bring oblivion unto the unbelievers!");

            var baits = BaitOrder == TrinityOrder.HealersMeleeRanged ? new[] { Role8.H1, Role8.D1, Role8.D3 }
                : BaitOrder == TrinityOrder.MeleeRanged ? new[] { Role8.D1, Role8.D3 }
                : new[] { Role8.D1, Role8.D3, Role8.H1 };
            var starts = new[] { 13.275, 34.404, 58.966, 92.133, 113.388, 138.839, 172.075, 193.222 };
            var trinity = new[] { 28.461, 52.980, 86.118, 107.314, 132.849, 165.985, 187.217, 213.755 };
            const double enrage = 219.828;
            timeline.At(0, () =>
            {
                var north = OutsideHitbox(Scene.ThordanP7.Entity.HitboxRadius, π);
                MoveAll(slot => slot < 2 ? north : Scene.Party[slot].Pos, 0, starts[0], urgent: true);
            }, "Hold the exaflare start spots");
            for (var i = 0; i < starts.Length; i++)
            {
                var start = starts[i];
                var occurrence = i / 3 + 1;
                var nextCast = i + 1 < starts.Length ? starts[i + 1] : enrage;
                var nextTank = 0;
                timeline.At(trinity[i] + TrinityInterval + 0.12, HoldCardinal, $"Hold cardinals after Trinity {i + 1}");
                if (i + 1 < starts.Length)
                    timeline.At(nextCast + 0.1, SwapTanks, $"Tank swap after Trinity {i + 1}");

                void HoldCardinal()
                {
                    var order = Scene.EnmitySlots();
                    nextTank = order.Second;
                    var heading = Center.HeadingTo(Scene.Party[order.First].Pos).RadToDir4().Dir4ToRad();
                    Move(order.First, OutsideHitbox(Scene.ThordanP7.Entity.HitboxRadius, heading),
                        nextCast - 0.12, nextCast, urgent: true);
                }

                void SwapTanks()
                {
                    // 等下一轮读条锁定正面，再由上一组的二仇挑衅。已经换过仇恨时保持现状。
                    if (nextTank < 2 && nextTank != Self && Scene.EnmitySlots().Second == nextTank)
                        Scene.Party[nextTank].Provoke(Scene.ThordanP7);
                }

                // 各组的三剑一体沿用本轮剑位，剑位在对应读条开始时按托尔丹的实际朝向确定。
                var firstBait = baits[i % baits.Length];
                var firstHit = trinity[i] - start;
                switch (i % 3)
                {
                    case 0:
                        var group = i;
                        var exaflare = CreateSubPreset<P71百京核爆剑>();
                        exaflare.FirstBait = firstBait;
                        timeline.At(start, () => Play(exaflare.BuildMechanic(group, firstHit)), $"Exaflare's Edge {occurrence}");
                        break;
                    case 1:
                        var towers = CreateSubPreset<P72死亡轮回剑>();
                        towers.FirstBait = firstBait;
                        towers.TowerMode = TowerForRound(occurrence);
                        timeline.At(start - P72死亡轮回剑.RaiseLead, towers.BuildMechanic(i, firstHit));
                        break;
                    case 2:
                        var flares = CreateSubPreset<P73十亿核爆剑>();
                        flares.FirstBait = firstBait;
                        timeline.At(start, flares.BuildMechanic(i, firstHit));
                        break;
                }
            }

            timeline.At(enrage, () => Play(BuildEnrage()), "Morn Afah's Edge");
            if (PlayEnrage)
                return timeline;
            timeline.At(222.722, () => Scene.DefeatBoss(Scene.ThordanP7), "Dragon-king Thordan defeated");
            timeline.At(222.775, Scene.LogDutyComplete, "Log the clear");
            timeline.At(222.821, () => SetEnvironment(Scene.Complete, 2), "Switch to the clear scene");
            const double completeAt = 224;
            timeline.At(completeAt, Complete, "Practice done");
            timeline.At(completeAt + 1, () => Scene.Party[Self].ShowItemGain(TotemItemId, 1), "Get the Dragonsong totem");
            timeline.At(230.807, () => Scene.ThordanP7.ActorControl(ActorControlCategory.DeadFadeOut), "Dragon-king Thordan fades out");
            timeline.At(232.343, () => Scene.ThordanP7.Despawn(), "Remove Dragon-king Thordan");
            return timeline;
        }

        private SimTimeline BuildEnrage()
        {
            var timeline = new SimTimeline();
            var heading = Scene.ThordanP7.Heading;
            var directions = P7SwordDirections(UnitVector(heading));
            var centers = directions.Select(SwordCenter).ToArray();
            var actions = new[] { Actions.无尽顿悟剑_左塔, Actions.无尽顿悟剑_右塔, Actions.无尽顿悟剑_后塔 };
            var spent = new HashSet<SimActor>();
            timeline.At(0, () =>
            {
                Scene.ThordanP7.Cast(Actions.无尽顿悟剑_读条, heading: heading);
                for (var i = 0; i < 3; i++)
                    Scene.NextDummy(centers[i]).Cast(actions[i]).OnHit(RecordSpent);
            }, "Morn Afah's Edge cast");
            if (!PlayEnrage)
                return timeline;

            var positions = directions.Select(direction => TowerPosition(direction, inside: true)).ToArray();
            var firstSoakers = new[] { 2, 3, 4 };
            var secondSoakers = new[] { 5, 6, 7 };

            timeline.At(0.93, () =>
            {
                for (var i = 0; i < firstSoakers.Length; i++)
                    Move(firstSoakers[i], positions[i], (5.2, 10.2), 10.90);
                foreach (var slot in AllSlots.Except(firstSoakers))
                    Move(slot, SimPosition.Ellipse(Center, 0.22f), (5.2, 10.2), 13.92);
            }, "Morn Afah's Edge: three solo towers");
            timeline.At(10.8, () =>
            {
                for (var i = 0; i < secondSoakers.Length; i++)
                    Move(secondSoakers[i], positions[i], (12.4, 13.5), 13.98);
            }, "Morn Afah's Edge: next towers");
            var pulses = new[] { (Swing: 13.11, Hit: 13.92, Blast: 14.99), (Swing: 16.16, Hit: 16.97, Blast: 18.05) };
            for (var pulse = 0; pulse < pulses.Length; pulse++)
            {
                var timing = pulses[pulse];
                var final = pulse == pulses.Length - 1;
                var empty = new List<int>();
                timeline.At(timing.Swing, () => Scene.ThordanP7.Execute(Actions.无尽顿悟剑_挥剑, heading: heading), "Morn Afah's Edge swing");
                timeline.At(timing.Hit, () =>
                {
                    for (var i = 0; i < centers.Length; i++)
                        if (!HitEnrageTower(i, Actions.无尽顿悟剑_塔内攻击))
                            empty.Add(i);
                }, "Morn Afah's Edge tower hits");
                timeline.At(timing.Blast, ResolveMissedTowers, "Morn Afah's Edge empty towers");

                void ResolveMissedTowers()
                {
                    foreach (var i in empty)
                        HitEnrageTower(i, Actions.无尽顿悟剑_狂暴);
                    if (final)
                        throw new SimMechanicFailedException("Morn Afah's Edge enrage");
                }
            }
            return timeline;

            void RecordSpent(ActionResult result)
                => spent.UnionWith(result.HitActors.Where(actor => !actor.JudgementInvulnerable));

            bool HitEnrageTower(int tower, ActionDef action)
            {
                // 每次攻击前排除已倒下的队员，保留其他队员原有的槽位。
                var snapshot = PartySnapshot.Capture(Scene.Party.Select(actor => spent.Contains(actor) ? null : actor));
                var result = Scene.NextDummy(centers[tower]).Execute(action, snapshot: snapshot);
                RecordSpent(result);
                return result.Hits.Count != 0;
            }
        }
    }

    internal enum TrinityOrder
    {
        MeleeRangedHealers,
        HealersMeleeRanged,
        MeleeRanged
    }
}
