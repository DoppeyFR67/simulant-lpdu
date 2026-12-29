using Simulant.Content.U6b.ActionDefs;
using Simulant.Content.U6b.Mechanics;
using Simulant.Content.U6b.StatusDefs;
using Simulant.Core.Environment;
using Simulant.Game.FFCS.Client.Game.UI;
using Simulant.Simulation;
using Simulant.Simulation.Checks;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Options;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Numerics;
using static Simulant.Content.U6b.Scene;
using static Simulant.Utils.Maths;

namespace Simulant.Content.U6b.Presets
{
    /// <summary>双子合体后两轮速射式波动炮、两组三手和六个狙击点，停在 P3 可选中前。</summary>
    [PhaseSelectionOrder(2.5)]
    internal sealed partial class P25分散分摊 : U6bPreset
    {
        internal enum ArmOrder
        {
            [RandomEnum(North, South)]
            Random,
            North,
            South
        }

        public override string Name => "P3 Transition (white / purple)";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 12, 26);
        public override PhaseData Phase => Scene.P2;
        public override string Description =>
            "LPDU line-up in the south, west to east: R1 M1 T1 H1 | H2 T2 M2 R2.\n" +
            "Spreads step back, stacks step forward, nobody else moves. Then everyone goes to the wall.";
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            Choice(nameof(Priority), "Line-up order", PrioLpduTransition,
                (PrioLpduTransition, "LPDU: R1 M1 T1 H1 H2 T2 M2 R2"),
                (PrioTHD, "CN: T1 T2 H1 H2 M1 M2 R1 R2"),
                (PrioHTDH, "H1 T1 T2 M1 M2 R1 R2 H2")),
            AutoMarkByPriorityOption(),
            Choice(nameof(FirstArms), "First fists", ArmOrder.Random,
                (ArmOrder.Random, "Random"), 
                (ArmOrder.North, "North one first"), 
                (ArmOrder.South, "South one first"))
        };

        // 最后三手在第 31 秒开始退场，两秒后回收。演出结束前保持 P3 本体不可选中。
        internal const double EndAt = 34.3;
        protected override int HelperCount => 12;
        internal ArmOrder FirstArms { get; set; }
        private readonly 巨能爆散_左右臂[] _arms = new 巨能爆散_左右臂[6];
        private int[] _armOrder;
        private int[] _slots;
        private int[] _shotOrder;

        protected override void LoadSubPresetOptions(PresetConfiguration options)
        {
            Priority = options.Read(nameof(Priority), PrioLpduTransition);
            AutoMarkByPriority = options.Read(nameof(AutoMarkByPriority), false);
            FirstArms = ArmOrder.Random.ResolveRandom(Random);
        }

        protected override void PrepareBosses()
        {
            Scene.PrepareLandedTwins(Center, transition: true);
            Scene.OmegaF2M.SetHp(1);
            Scene.OmegaM2F.SetHp(1);
        }

        internal override SimPosition InitialPartyPosition(int slot)
            => SimPosition.Ellipse(Center - new Vector2(0, 5), 5);

        internal override SimTimeline BuildExercise()
        {
            var timeline = new SimTimeline();
            // 完整阶段已打断激光骤雨。单练从相同的 F 退场技能开始，宝宝椅据此初始化点名。
            timeline.At(0, () => Scene.OmegaM2F.Execute(Actions.双子退场F), "F leaves");
            timeline.At(0, BuildMechanic());
            timeline.At(EndAt, Complete, "Rings end");
            return timeline;
        }

        internal SimTimeline BuildMechanic()
        {
            var timeline = new SimTimeline();
            BuildTransition(timeline);
            _armOrder = Random.Shuffled(0, 1, 2, 3, 4, 5);
            _slots = Random.Shuffled(AllSlots);
            // 分散、分摊、无点名分别排序。分摊与无点名按组内名次配对。
            var priority = Comparer<int>.Create((a, b) => Priority[a].CompareTo(Priority[b]));
            Array.Sort(_slots, 0, 4, priority);
            Array.Sort(_slots, 4, 2, priority);
            Array.Sort(_slots, 6, 2, priority);
            _shotOrder = Random.Shuffled(0, 1, 2, 3, 4, 5);
            timeline.At(0, () => MoveAll(slot => LineUp(slot), (3.5, 6), 9.3), "Line up in the south");
            timeline.At(6.4, SpawnArms, "Spawn six fists");
            timeline.At(9.3, AssignSnipers, "Four spreads and two stacks");
            timeline.At(9.35, 速射式波动炮.Build(this, 1));
            timeline.At(11.2, GoToWall, "Everyone goes to the wall");
            timeline.At(12.3, () => RevealArms(0), "First three fists appear");
            timeline.At(15.35, () => RevealArms(1), "Second three fists appear");
            timeline.At(17.55, 速射式波动炮.Build(this, 2));
            timeline.At(18.6, () => MoveAll(slot => Crossing(slot, false, true), 20.2, 20.85, urgent: true), "Go into the third ring");
            timeline.At(20.85, () => MoveAll(slot => Crossing(slot, false, false), 25, 26.8), "Back to the edge, away from the first fists");
            timeline.At(23.3, () => ClearPriorityMarks(SniperMarks), "Clear sniper markers");
            timeline.At(24.4, () => CastArms(0), "Colossal Blow, first fists");
            timeline.At(26.8, () => MoveAll(slot => Crossing(slot, true, true), 28.1, 29.2, urgent: true), "Cross the third ring for spreads and stacks");
            timeline.At(26.95, () => CastArms(1), "Colossal Blow, second fists");
            timeline.At(28.45, () => HideArms(0), "First fists leave");
            timeline.At(29.2, () => MoveAll(SimPosition.Ellipse(Center, 6), (30.5, 32), EndAt), "Back to middle after the fists");
            timeline.At(31, () => HideArms(1), "Second fists leave");
            return timeline;
        }

        /// <summary>分散按西、西南、东南、东排列，分摊与无点名分别占西北和东北。</summary>
        private static readonly int[] DirN6ByOrder = { 1, 2, 3, 4, 0, 5, 0, 5 };
        private static readonly MarkerType[] SniperMarks =
        {
            MarkerType.Attack1, MarkerType.Attack2, MarkerType.Attack3, MarkerType.Attack4,
            MarkerType.Bind1, MarkerType.Bind2, MarkerType.Stop1, MarkerType.Stop2
        };

        /// <summary>LPDU line: from 9 yalms west to 9 east, 6 south of the middle, in line-up order with a small gap at the centre.</summary>
        private SimPosition LineUp(int slot, float step = 0)
        {
            var place = Priority[slot] - '1';
            var x = 2.45f * (place - 3.5f) + (place < 4 ? -0.45f : 0.45f);
            return SimPosition.Ellipse(Center + new Vector2(x, 6 + step), 0.3f);
        }

        private void AssignSnipers()
        {
            foreach (var index in _shotOrder)
            {
                var status = index < 4 ? Statuses.狙击式波动炮 : Statuses.狙击式大功率波动炮;
                Scene.Party[_slots[index]].SetStatus(status.OnExpire(_ => Snipe(index)));
            }
            MarkByPriority(_slots, SniperMarks);
            // Everybody shows what they got: spreads step back, stacks step forward, the other two stay.
            for (var i = 0; i < _slots.Length; i++)
                Move(_slots[i], LineUp(_slots[i], i < 4 ? 4.4f : i < 6 ? -5 : 0), (10.3, 10.8), 11.2);
        }

        /// <summary>
        /// The first ring bursts in the middle at 14.35 (6 yalms), the next covers 6 to 12 yalms at 16.41. Spreads walk along the south.
        /// Stacks and the two without a debuff pass Omega on the side they stand on, so nobody is in the middle by then.
        /// </summary>
        private void GoToWall()
        {
            for (var i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                var spot = SimPosition.Ellipse(Center + PolarDir(19, DirN6ByOrder[i], -6), 0.8f);
                if (i < 4)
                {
                    Move(slot, spot, (14.5, 16), 18.6);
                    continue;
                }
                if (slot == Self)
                    continue;
                var actor = Scene.Party[slot];
                var beside = Center + new Vector2(actor.Pos.X < Center.X ? -7.5f : 7.5f, -3);
                actor.MoveForMechanic(spot, new[] { beside }, (TimelineOrigin + 14.5, TimelineOrigin + 16), TimelineOrigin + 18.6, urgent: false);
            }
        }

        private void Snipe(int index)
        {
            var slot = _slots[index];
            var spread = index < 4;
            var action = spread ? Actions.狙击式波动炮 : Actions.狙击式大功率波动炮;
            var name = spread ? $"Purple spread {index + 1}" : $"White stack {index - 3}";
            var expected = spread ? new[] { slot } : new[] { slot, _slots[index + 2] };
            Scene.Run(new AreaCheck(name, action, slot).RequireSlots(expected).ReportTo(this, slot).FromDummy(Scene, Scene.Party[slot], Center));
        }

        /// <summary>第二轮从距先炸手较远的一侧穿向已炸侧。外点半径 19 米，内点 17 米（宝宝椅触发器）。</summary>
        private SimPosition Crossing(int slot, bool crossed, bool inside)
        {
            var dirN6 = DirN6ByOrder[Array.IndexOf(_slots, slot)];
            var angle = dirN6.DirToRad(-6);
            var sign = (dirN6 % 2 == 0) == (FirstArms == ArmOrder.North) ? 1 : -1;
            var offset = crossed ? 4.18 : -3;
            var radius = inside ? 17 : 19;
            var forward = Math.Sqrt(radius * radius - offset * offset);
            var point = Center + Polar(forward, angle) + Polar(sign * offset, angle - π / 2);
            return SimPosition.Ellipse(point, 0.8f);
        }

        private void SpawnArms()
        {
            for (var i = 0; i < _arms.Length; i++)
                _arms[i] = new 巨能爆散_左右臂(this, left: i >= 3);
        }

        /// <summary>三只左臂和三只右臂打乱后分两批出现，每批在半径 14 米的圆上相隔 120°。</summary>
        private void RevealArms(int group)
        {
            var firstDir6 = (FirstArms == ArmOrder.North ? 0 : 1) ^ group;
            for (var i = 0; i < 3; i++)
            {
                var index = _armOrder[group * 3 + i];
                var dir6 = firstDir6 + i * 2;
                _arms[index].Show(dir6);
            }
        }

        private void CastArms(int group)
        {
            for (var i = 0; i < 3; i++)
                _arms[_armOrder[group * 3 + i]].Cast(group + 1);
        }

        private void HideArms(int group)
        {
            for (var i = 0; i < 3; i++)
                _arms[_armOrder[group * 3 + i]].Hide();
        }
    }
}
