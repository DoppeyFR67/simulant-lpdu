using Simulant.Content.U5a.ActionDefs;
using Simulant.Core.Environment;
using Simulant.Simulation;
using Simulant.Simulation.Checks;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U5a.Presets
{
    [PhaseSelectionOrder(4)]
    internal sealed class P4神圣大审判 : SimPresetBase<Scene>
    {
        protected override Scene CreateScene(SimEntityManager entities) => new Scene(_host, entities);

        internal override bool IsSolo => true;
        public override int TerritoryId => 887;
        public override string Name => "P4 Almighty Judgment";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 11, 14);
        public override PhaseData Phase => Scene.P4;
        public override WaymarkLayout Waymarks => Scene.Waymarks;
        public override int Level => 80;
        public override string Description =>
            "Remember the three sets of fire tells, then dodge them in that order. The Irresistible Grace stack is only for show.\n\n" +
            "Left, middle and right are the three sets, named after the three spots just south of the boss.";

        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Choice(nameof(FlareOrder), "Fire order", JudgmentOrder.Random,
                (JudgmentOrder.Random, "Random"),
                (JudgmentOrder.LeftMiddleRight, "Left - middle - right"),
                (JudgmentOrder.LeftRightMiddle, "Left - right - middle"),
                (JudgmentOrder.MiddleLeftRight, "Middle - left - right"),
                (JudgmentOrder.MiddleRightLeft, "Middle - right - left"),
                (JudgmentOrder.RightLeftMiddle, "Right - left - middle"),
                (JudgmentOrder.RightMiddleLeft, "Right - middle - left")),
        };

        private static readonly string[] Orders =
        {
            "LMR",
            "LRM",
            "MLR",
            "MRL",
            "RLM",
            "RML"
        };

        internal JudgmentOrder FlareOrder { get; set; }
        // 每组最多 9 个预兆，1.5 秒后自动结算。三组落点全部轮换一遍才开始播放爆炸。
        protected override int HelperCount => 25;

        protected override void OnStart()
        {
            var boss = Scene.PrepareAlexander();
            var timeline = new SimTimeline();
            timeline.At(0, () => boss.CastUntargeted(Actions.神圣大审判_读条), "Almighty Judgment cast");
            timeline.At(6.1, BuildFlares());

            var myself = Scene.Party[Self];
            // 神圣大审判读条 2.7 秒，结束 3.5 秒后持续朝向玩家，直到株连开始读条。
            timeline.At(6.2, () => boss.FollowTopEnmity = EnmityFollowMode.FacingOnly, "Perfect Alexander starts to face top aggro");

            timeline.At(14.1, () =>
            {
                boss.FollowTopEnmity = EnmityFollowMode.Disabled;
                boss.Cast(Actions.株连, target: myself);
            }, "Irresistible Grace cast, facing locked");

            timeline.At(20, Complete, "Almighty Judgment ends");
            StartCombat(() => boss.SetPartyEnmity(100), () => Play(timeline));
        }

        // 北起五行、西起五列。第 4 行中间三点依次对应左、中、右三组。
        private static readonly string[] Layout =
        {
            "LRMRL",
            "MMRLR",
            "RLLLM",
            "MLMRR",
            "LMRML"
        };

        /// <summary>预兆和爆炸共用同一组落点，选项只改变三组的顺序。</summary>
        private SimTimeline BuildFlares()
        {
            var timeline = new SimTimeline();
            var cells = string.Concat(Layout);
            var columns = Layout[0].Length;
            var groups = Enumerable.Range(0, cells.Length).ToLookup(i => cells[i],
                i => new Vector2(84 + 8 * (i % columns), 84 + 8 * (i / columns)));
            var order = Orders[(int)FlareOrder];
            for (var i = 0; i < order.Length; i++)
            {
                var group = groups[order[i]];
                var name = $"Set {i + 1} ({order[i]}) fire";
                var showAt = 2 * i;
                timeline.At(showAt, () =>
                {
                    foreach (var position in group)
                        Scene.NextDummy(position).CastUntargeted(Actions.神圣大审判_预兆);
                }, name + " tell");
                timeline.At(showAt + 8, () => ResolveFlares(name, group), name + " explodes");
            }
            return timeline;
        }

        /// <summary>地火逐个爆炸，每轮只提示一次命中。</summary>
        private void ResolveFlares(string name, IEnumerable<Vector2> positions)
        {
            var hits = new List<int>();
            foreach (var position in positions)
            {
                var flare = Scene.NextDummy(position).ExecuteUntargeted(Actions.神圣大审判_结算);
                hits.AddRange(flare.Hits.Select(member => member.Slot));
            }

            if (hits.Count > 0)
                Report(MechanicError.Fixed(name, Array.Empty<int>(), hits).WithAttribution(new[] { Self }));
        }

        protected override string FormatFailure(MechanicError error) => "[Almighty Judgment] " + error.Format(null, slot => "you");
    }

    internal enum JudgmentOrder
    {
        [RandomEnum(LeftMiddleRight, LeftRightMiddle, MiddleLeftRight, MiddleRightLeft, RightLeftMiddle, RightMiddleLeft)]
        Random = -1,
        LeftMiddleRight,
        LeftRightMiddle,
        MiddleLeftRight,
        MiddleRightLeft,
        RightLeftMiddle,
        RightMiddleLeft,
    }
}
