using Simulant.Content.U6a.EntityDefs;
using Simulant.Content.U6a.ActionDefs;
using Simulant.Content.U6a.Mechanics;
using Simulant.Core.Environment;
using Simulant.Simulation;
using Simulant.Simulation.Checks;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static Simulant.Utils.Maths;

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(7.2)]
    internal sealed class P72死亡轮回剑 : U6aPreset
    {
        public override string Name => "P7-2 Akh Morn's Edge (towers)";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 12, 21);
        public override string Description => "With 1/1/6, the tank alone in the back tower needs invuln for every hit.";
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            Choice(nameof(TowerMode), "Tower split", BackTower.Shared,
                "With 1/1/6 the group takes the left tower.",
                (BackTower.Shared, "3/3/2"),
                (BackTower.MT, "1/1/6 (T1 invulns in the back)"),
                (BackTower.ST, "1/1/6 (T2 invulns in the back)")),
            BaitPairOption(Role8.D3)
        };

        public BackTower TowerMode { get; set; }

        protected override int HelperCount => 6;

        // 托尔丹在读条前 0.1 秒举剑。
        internal const double RaiseLead = 0.1;

        protected override SimTimeline BuildExercise()
        {
            var timeline = new SimTimeline();
            timeline.At(3 - RaiseLead, BuildMechanic(1, 21.49 - 3));
            timeline.At(27.3, Complete, "Akh Morn's Edge ends");
            return timeline;
        }

        internal SimTimeline BuildMechanic(int group, double firstHit)
        {
            var occurrence = group / 3 + 1;
            var timeline = new SimTimeline();
            timeline.At(0, () => Scene.ThordanP7.SetModelState(Npcs.托尔丹举剑), $"Akh Morn's Edge {occurrence}: sword up");
            timeline.At(RaiseLead, () => Play(BuildTowers(occurrence)), $"Akh Morn's Edge {occurrence}");
            timeline.At(RaiseLead + firstHit - TrinityLead, BuildTrinity(group));
            return timeline;
        }

        private SimTimeline BuildTowers(int occurrence)
        {
            var heading = Scene.ThordanP7.Heading;
            var timeline = new SimTimeline();
            var ice = Random.Next(2) == 0;
            var directions = P7SwordDirections(UnitVector(heading));
            var centers = directions.Select(SwordCenter).ToArray();
            SwordOrigins = centers.Select(point => (point, 0f)).ToArray();
            var soloTank = TowerMode == BackTower.Shared ? (int?)null : TowerMode == BackTower.MT ? 0 : 1;
            var assignments = soloTank.HasValue ? new[]
            {
                new[] { 2, 3, 4, 5, 6, 7 }, new[] { 1 - soloTank.Value }, new[] { soloTank.Value }
            } : new[]
            {
                new[] { 2, 4, 6 }, new[] { 3, 5, 7 }, new[] { 0, 1 }
            };
            var casts = new[] { Actions.死亡轮回剑_左塔, Actions.死亡轮回剑_右塔, Actions.死亡轮回剑_后塔 };
            var name = $"Akh Morn's Edge {occurrence}";
            var count = 4 + occurrence;
            double HitAt(int pulse) => 6.67 + 2.18 + (pulse - 1) * 1.073;
            timeline.At(0, () =>
            {
                // 连续挥剑期间不随换坦转向，三塔末击后仍受本体最后一击的动画锁限制。
                Scene.ThordanP7.SuspendBehavior(HitAt(count - 1));
                Scene.ThordanP7.Cast(Actions.死亡轮回剑_读条, heading: heading);
                for (var i = 0; i < centers.Length; i++)
                    Scene.NextDummy(centers[i]).BeginCast(casts[i]);
            }, name + " cast with three towers");
            timeline.At(0.94, () =>
            {
                for (var i = 0; i < centers.Length; i++)
                {
                    var safe = TowerPosition(directions[i], ice);
                    foreach (var slot in assignments[i])
                        Move(slot, safe, (3.0, 6.2), 6.75 + count * 1.07);
                }
            }, name + " groups go into the towers on the safe half");
            if (soloTank.HasValue && soloTank.Value != Self)
                timeline.At(6.2, () => Scene.Party[soloTank.Value].UseInvulnerability(), name + " bot tank in the back tower uses invuln");
            timeline.At(6.67, () => ResolveTowers(name, centers, assignments, casts), name + " towers, first hit");
            timeline.At(0, 阿斯卡隆冰焰.Build(this, 6.79, ice, heading, name));
            timeline.At(HitAt(count - 1) - 0.85, () => Scene.ThordanP7.SetModelState(Npcs.龙威骑神托尔丹.ModelState),
                name + " normal stance again before the last hit");
            var followups = new[] { Actions.死亡轮回剑_左右塔连击, Actions.死亡轮回剑_左右塔连击, Actions.死亡轮回剑_后塔连击 };
            for (var i = 1; i < count; i++)
            {
                var pulse = i;
                var swing = pulse == count - 1 ? Actions.死亡轮回剑_最后一击 : Actions.死亡轮回剑_挥剑;
                timeline.At(HitAt(pulse) - 0.80, () => Scene.ThordanP7.Execute(swing, heading: heading), name + " more swings");
                timeline.At(HitAt(pulse), () => ResolveTowers($"{name} / hit {pulse + 1}", centers, assignments,
                    followups), name + " repeated stacks");
            }
            return timeline;
        }

        private void ResolveTowers(string name, Vector2[] centers, int[][] assignments, ActionDef[] actions)
        {
            for (var i = 0; i < centers.Length; i++)
                Scene.Run(CreateTower(centers[i], i));

            AreaCheck CreateTower(Vector2 point, int index)
            {
                var expected = assignments[index];
                var label = name + (index == 0 ? " / left tower" : index == 1 ? " / right tower" : " / back tower");
                var tower = new AreaCheck(label, actions[index], point)
                {
                    Visual = PlayTower
                }.RequireSlots(expected);
                if (index != 2 || expected.Length != 1)
                    return tower.ReportTo(this);

                var tank = expected[0];
                tower.Rule = members => members.Any(member => member.Slot == tank && !member.Actor.JudgementInvulnerable)
                    ? $"{Roles[tank]} was alone in the back tower with no invuln up for this hit" : null;
                tower.Failed = ReportSoloTower;
                return tower;

                void ReportSoloTower(CheckResult result)
                {
                    var error = result.DescribeFailure(label, expected);
                    if (error.Missing.Count == 0 && error.Extra.Count == 0)
                        error.WithAttribution(expected, "you had no invuln up for this back tower hit");
                    Report(error, result);
                }

                void PlayTower(CheckResult result)
                {
                    Scene.NextDummy(point).Execute(actions[index], result: result);
                    if (result.Participants.Count == 0)
                        Scheduler.ScheduleRelativeToNode(1.1, () => Scene.NextDummy(point).Execute(Actions.死亡轮回剑_漏塔),
                            label + " empty tower explosion", finishOnMechanicFailure: true);
                }
            }
        }
    }

    internal enum BackTower
    {
        Shared,
        MT,
        ST
    }
}
