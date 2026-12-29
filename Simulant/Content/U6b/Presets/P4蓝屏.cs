using Simulant.Content.U6b.ActionDefs;
using Simulant.Content.U6b.EntityDefs;
using Simulant.Content.U6b.Mechanics;
using Simulant.Content.U6b.StatusDefs;
using Simulant.Core;
using Simulant.Core.Environment;
using Simulant.Simulation;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using static Simulant.Content.U6b.Scene;
using static Simulant.Utils.Maths;

namespace Simulant.Content.U6b.Presets
{
    /// <summary>从欧米茄系统关闭开始，处理三轮波动炮和两次速射式波动炮，至蓝屏结算。</summary>
    [PhaseSelectionOrder(4)]
    internal sealed class P4蓝屏 : U6bPreset
    {
        public override PhaseData Phase => Scene.P4;
        public override string Name => "P4 Wave Cannon + Blue Screen";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 12, 29);
        public override string Description =>
            "LPDU: T R H M from north to south, group 1 west, group 2 east.\n" +
            "Two stacks on one side: the southmost one goes over and the other side's melee fills in.";
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            new CheckBoxOption(nameof(TankSolo), "Tanks may solo a stack", false,
                "LPDU option for stacks 1 and 2: a marked bot tank goes north alone, everybody else takes the other stack.")
        };

        internal bool TankSolo { get; set; }

        protected override void LoadSubPresetOptions(PresetConfiguration options)
            => TankSolo = options.Read(nameof(TankSolo), false);

        // 单练沿用 P4 天气，场地效果从 P3 末尾开始，先关闭 0x14，等系统关闭后再播放。
        public override IReadOnlyList<ushort?> InitialMapEffects => Scene.P3.MapEffectFlags;
        protected override bool KeepPlayerPosition => true;
        protected override double StartDelay => 0;

        // 八束追击读条期间另有八束分散，第三轮还会同时开始速射式波动炮。
        protected override int HelperCount => 20;

        internal const double EndAt = 63.5;
        private const double RestartAt = 7.1;
        private static readonly SimHpTrack HpTrack = new SimHpTrack(
            (0, Npcs.欧米茄_P4.MaxHp), (4.671, 4490598), (9.129, 4177938), (14.842, 3720682),
            (19.251, 3313462), (24.786, 2984563), (29.770, 2733067), (34.863, 2424939),
            (39.838, 2169012), (44.939, 1692131), (49.789, 1239772), (54.978, 744517));

        /// <summary>Spread directions by slot, 16 steps counterclockwise from north. West T1 R1 H1 M1, east T2 R2 H2 M2, north to south.</summary>
        private static readonly int[] SpreadDir16BySlot = { 3, 13, 5, 11, 6, 10, 4, 12 };

        /// <summary>Where a group resolves its stack: 0 west, 1 east, 2 and 3 the spots in the north for a tank who solos.</summary>
        private static readonly int[] StackDir16s = { 7, 9, 1, 15 };

        protected override void PrepareBosses() => Scene.PrepareP4Omega();

        internal override SimPosition InitialPartyPosition(int slot) => SimPosition.Ellipse(Center, 10);

        protected override void SetOpeningEnmity() => Scene.StartP34Combat();

        internal override SimTimeline BuildExercise() => BuildMechanic().At(EndAt, Complete, "Blue Screen ends");

        /// <summary>以 7B47 为零点。停机、重启和蓝屏使用同一具欧米茄本体。</summary>
        internal SimTimeline BuildMechanic()
        {
            var boss = Scene.OmegaP34;
            var timeline = new SimTimeline();
            timeline.At(0, ShutDown, "Shutdown");
            timeline.At(0, () => MoveAll(SpreadPosition, (2.1, RestartAt), 22.15), "Wave Cannon spread");
            timeline.At(0.8, () => boss.SetModelState(4), "Omega shuts down");
            timeline.At(1.9, ChangeArena, "P4 arena");
            timeline.At(RestartAt, Restart, "Force reboot");
            timeline.At(7.9, () => boss.SetModelState(11), "Limits removed");
            timeline.At(15.25, P34调整面向.Build(boss));
            timeline.At(16.4, StartCannon, "Wave Cannon cast");
            timeline.At(26.55, () => boss.Execute(Actions.波动炮_连续发射), "Wave Cannon stack 1 motion");
            timeline.At(31.7, () => boss.Execute(Actions.波动炮_连续发射), "Wave Cannon spread 2 motion");
            timeline.At(36.85, () => boss.Execute(Actions.波动炮_强化), "Wave Cannon stack 2 motion");
            timeline.At(37.6, () => boss.SetModelState(5), "Omega powers up");
            timeline.At(41.9, () => boss.BattleTalk(35813, 4000), "Hardware limit dialogue");
            timeline.At(41.9, () => boss.Execute(Actions.波动炮_超负荷), "Wave Cannon spread 3 motion");
            timeline.At(47.05, () => boss.Execute(Actions.波动炮_崩溃), "Wave Cannon stack 3 motion");
            timeline.At(47.85, () => boss.SetModelState(6), "Omega hardware breaks down");
            timeline.At(53.2, () => MoveAll(SimPosition.Ellipse(Center, 7), (55, 57), 62.5), "Stay inside for Blue Screen");
            timeline.At(54.15, StartBlueScreen, "Blue Screen cast");

            AddWave(timeline, 1, 19);
            AddWave(timeline, 2, 29.15);
            AddWave(timeline, 3, 39.35);
            timeline.At(24.5, 速射式波动炮.Build(this, 1));
            timeline.At(41.9, 速射式波动炮.Build(this, 2));
            return timeline;

            void ShutDown()
            {
                boss.FollowTopEnmity = EnmityFollowMode.Disabled;
                boss.SetHp(1);
                boss.SetTargetable(false);
                boss.BattleTalk(35810, 5000);
                boss.Execute(Actions.系统关闭);
            }

            void ChangeArena()
            {
                Scene.PlayMapEffect(0x14, 2);
                if (_preset.Phase.Weather != Scene.P4.Weather)
                    SetWeather(Scene.P4.Weather, 2);
            }

            void Restart()
            {
                boss.BattleTalk(35811, 6000);
                boss.Execute(Actions.强制重启);
                boss.SetStatus(Statuses.超越界限);
                // 连练沿用 P3 本体。停机期间保持 1 点血，重启时切换血量上限并按 P4 子轴回放。
                boss.Entity.MaxHp = Npcs.欧米茄_P4.MaxHp;
                boss.SetTargetable(true);
                boss.SetHp(Npcs.欧米茄_P4.MaxHp);
                HpTrack.Play(boss, TimelineOrigin + RestartAt);
            }

            void StartCannon()
            {
                boss.ActorMove(boss.Pos3D, πf, 0);
                boss.BattleTalk(35812, 6000);
                boss.Cast(Actions.波动炮_P4读条, heading: πf);
            }

            void StartBlueScreen()
            {
                boss.BattleTalk(35814, 6000);
                boss.Cast(Actions.蓝屏_读条).OnHit(BlueScreen);
            }
        }

        /// <summary>本体隐去后，场中木人另读一次蓝屏，按转阶段成功的全场伤害结算。</summary>
        private void BlueScreen(ActionResult hit)
        {
            hit.Caster.SetTargetable(false);
            // 蓝屏清除 HW 疫苗。上溢通常已在「严重错误」结算时消耗。
            foreach (var actor in Scene.Party)
            {
                actor.RemoveStatus(Statuses.修复错误_同步);
                actor.RemoveStatus(Statuses.修复错误_上溢);
                actor.RemoveStatus(Statuses.修复错误_下溢);
                actor.RemoveStatus(Statuses.修复错误_性能);
            }
            Scene.NextDummy(Center, πf).Cast(Actions.蓝屏);
        }

        /// <summary>
        /// Markers, hits and movement of one round. With both stacks on one side, the southmost marked player goes over
        /// and the melee of the other side fills in. That only counts for this round, everybody spreads on their own spot again.
        /// </summary>
        private void AddWave(SimTimeline timeline, int round, double markAt)
        {
            var plan = "One stack on each side: everybody stays with their own group.";
            timeline.At(markAt, 波动炮P4.Build(this, round, out var targets, () => plan));
            var groups = SpreadDir16BySlot.Select(dir16 => dir16 < 8 ? 0 : 1).ToArray();
            if (groups[targets[0]] == groups[targets[1]])
            {
                var lower = targets.OrderBy(slot => Math.Abs(SpreadDir16BySlot[slot] - 8)).First();
                var melee = groups[lower] == 0 ? 5 : 4;
                var (side, across) = groups[lower] == 0 ? ("west", "east") : ("east", "west");
                plan = $"Both stacks were {side}: {Roles[lower]} (the southmost one) goes {across} and {Roles[melee]} fills in {side}.";
                (groups[lower], groups[melee]) = (groups[melee], groups[lower]);
            }

            // Optional in LPDU, for the first two stacks: one marked tank solos in the north, the party shares the other stack.
            if (TankSolo && round < 3)
            {
                var home = SpreadDir16BySlot.Select(dir16 => dir16 < 8 ? 0 : 1).ToArray();
                foreach (var tank in targets.Where(slot => slot < 2 && slot != Self).Take(1).ToArray())
                {
                    var other = targets.First(slot => slot != tank);
                    groups = AllSlots.Select(_ => home[other]).ToArray();
                    groups[tank] = home[tank] + 2;
                    plan = $"{Roles[tank]} solos in the north, everybody else takes the stack on {Roles[other]}.";
                    timeline.At(markAt + 7, () => HealingPractice.Current?.Guard(Scene.Party[tank]), $"{Roles[tank]} uses cooldowns for the solo stack");
                }
            }

            var stackAt = markAt + 7.45;
            if (round == 2)
                timeline.At(markAt + 3.15, DodgeIn, "Dodge in, then south to the stack");
            else
                timeline.At(markAt + 3.15, Stack, $"Wave Cannon stack {round} in place");
            if (round == 1)
                timeline.At(markAt + 8.1, ReturnOutside, "Around the outside to the spread spot");
            else if (round == 2)
                timeline.At(markAt + 8.1, () => MoveAll(SpreadPosition, 41.5, 42.5, urgent: true), "Straight back to the spread spot");
            else
            {
                // The second ring (6 to 12) hits at 48.96 and the third (12 to 18) at 51.02. Wait for the second, then step in.
                foreach (var slot in AllSlots)
                    timeline.At(49.35 + MovementRandom.NextDouble() * 0.4, () => StepInside(slot), "Step in after the second ring");
            }

            // The second ring hit at 31.56 and the third lands at 33.62. Everybody steps straight in at their own spot
            // and walks south inside of 12 yalms, where the stack is taken too.
            void DodgeIn()
            {
                foreach (var slot in AllSlots)
                {
                    if (slot == Self)
                        continue;

                    var actor = Scene.Party[slot];
                    var stack = InnerStackSpot(groups[slot]).Sample(MovementRandom);
                    var arc = SimPath.ArcWaypoints(Center, actor.Pos, stack, 10 + (float)MovementRandom.NextDouble());
                    actor.MoveForMechanic(stack, arc, TimelineOrigin + stackAt, TimelineOrigin + markAt + 8.1);
                }
            }

            void Stack()
            {
                var holdUntil = round == 3 ? 50.15 : markAt + 8.1;
                MoveAll(slot => Spot(StackDir16s[groups[slot]]), (markAt + 5.5, markAt + 7), holdUntil);
            }
        }

        /// <summary>Straight in to 11.25 yalms, inside the third ring (51.02) and the fourth (53.08).</summary>
        private void StepInside(int slot)
        {
            var heading = Center.HeadingTo(Scene.Party[slot].Pos);
            Move(slot, SimPosition.AnnularSector(Center, 11.25f, heading, 0.5f, 0), 50.95, 53.1, urgent: true);
        }

        /// <summary>分散与分摊位比标点向外偏 0.25 米。容差 1 米时，相邻 22.5° 的激光侧边仍有约 0.13 米余量。</summary>
        private static SimPosition Spot(int dir16) => SimPosition.Ellipse(Center + PolarDir16(13.25, dir16), 1);

        /// <summary>
        /// Stack 2 is taken inside the ring everybody just dodged into. 20° off south instead of 22.5° and half a yalm of play
        /// leave at least 0.3 yalms to the repeat lines of the melees, which are closer together this far in.
        /// </summary>
        private static SimPosition InnerStackSpot(int group)
        {
            var dir16 = StackDir16s[group];
            var tilt = group == 0 ? 1 / 9.0 : group == 1 ? -1 / 9.0 : 0;
            return SimPosition.Ellipse(Center + PolarDir16(11, dir16 + tilt), 0.5f);
        }

        private static SimPosition SpreadPosition(int slot) => Spot(SpreadDir16BySlot[slot]);

        /// <summary>第一轮分摊后沿半径 13 米的短弧返回，避开从场中依次炸开的前两圈。</summary>
        private void ReturnOutside()
        {
            foreach (var slot in AllSlots)
            {
                if (slot == Self)
                    continue;

                var actor = Scene.Party[slot];
                var destination = SpreadPosition(slot).Sample(MovementRandom);
                var arc = SimPath.ArcWaypoints(Center, actor.Pos, destination, 13);
                actor.MoveForMechanic(destination, arc, TimelineOrigin + 31.3, TimelineOrigin + 32.3);
            }
        }
    }
}
