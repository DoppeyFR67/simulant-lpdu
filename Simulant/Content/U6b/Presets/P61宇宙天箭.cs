using Simulant.Content.U6b.ActionDefs;
using Simulant.Content.U6b.Mechanics;
using Simulant.Core.Environment;
using Simulant.Simulation;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Checks;
using Simulant.Simulation.Options;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static Simulant.Content.U6b.Scene;
using static Simulant.Utils.Maths;

namespace Simulant.Content.U6b.Presets
{
    [PhaseSelectionOrder(6.1)]
    internal sealed class P61宇宙天箭 : U6bPreset
    {
        public override string Name => "P6-1 Cosmo Arrow";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 12, 28);
        public override PhaseData Phase => Scene.P6;
        public override string Description =>
            "First: everyone dodges together in the south-east. Tanks and healers sidestep next to the south line, DPS go out and in on the corner. Then T1 goes north-west and T2 north-east for the busters, the rest stack south-east.\n\n" +
            "Second: two per corner, NW T1 R1, NE T2 R2, SW H1 M1, SE H2 M2. For the spread step tanks and healers move next to the north-south line, DPS next to the east-west line. After two sets of Wave Cannon stack south with both tanks in front.";

        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            Choice(nameof(Occurrence), "Which arrows", P6Occurrence.First,
                (P6Occurrence.First, "First, into Cosmo Dive"),
                (P6Occurrence.Second, "Second, into Wave Cannon")),
            Choice(nameof(ArrowMode), "Arrow pattern", ArrowMode.Random,
                (ArrowMode.Random, "Random"),
                (ArrowMode.OutsideFirst, "Outside first"),
                (ArrowMode.InsideFirst, "Inside first")),
        };

        internal ArrowMode ArrowMode { get; set; }

        internal P6Occurrence Occurrence { get; set; }

        // 两组宽直线共取用 12 次木人，第二组 7.7 秒读条结束前还会结算第一组的 2 或 4 条宽直线。
        // 后续每轮最多 8 条直线。
        protected override int HelperCount => 20;

        protected override void PrepareBosses() => Scene.PrepareP6Omega();

        internal override SimPosition InitialPartyPosition(int slot) => AutoAttackSpot(slot, Self == 7 ? 6 : 7, afterDive: false);

        protected override void SetOpeningEnmity()
        {
            Scene.StartP6Combat();
            Scene.ApplyBrilliantLight();
            MoveAll(slot => Scene.Party[slot].Pos, Now, Now + StartDelay);
        }

        protected override void LoadSubPresetOptions(PresetConfiguration options)
            => ArrowMode = ArrowMode.Random.ResolveRandom(Random);

        internal override SimTimeline BuildExercise()
        {
            _host.LogSim($"[Cosmo Arrow] You are {Roles[Self]}. {(Occurrence == P6Occurrence.First ? "First arrows, then Cosmo Dive" : "Second arrows, then Wave Cannon")}. {(ArrowMode == ArrowMode.InsideFirst ? "Inside first" : "Outside first")}.");
            var timeline = BuildMechanic(Occurrence);
            timeline.At(FollowupHit(Occurrence) + 1, Complete, "Cosmo Arrow ends");
            return timeline;
        }

        /// <summary>两次天箭各自抽取内外顺序，后续技能由本轮在完整阶段中的位置决定。</summary>
        internal SimTimeline BuildMechanic(P6Occurrence occurrence)
        {
            var timeline = new SimTimeline();
            timeline.At(0, () => Scene.OmegaP6.Cast(Actions.宇宙天箭_读条), "Cosmo Arrow cast");
            AddArrows(timeline);
            var finish = FollowupHit(occurrence);
            foreach (var slot in AllSlots)
            {
                timeline.AtEach(Route(ArrowMode, occurrence, slot), move => move.Start, MoveStep, _ => $"{Roles[slot]} arrow movement");

                void MoveStep(RouteStep move)
                {
                    if (move.Start == 0)
                        Move(slot, move.Area, (3, move.Arrival), finish + 1);
                    else
                        Move(slot, move.Area, move.Arrival, finish + 1, urgent: true);
                }
            }

            timeline.At(FollowupCast(occurrence), occurrence == P6Occurrence.First
                ? 宇宙龙炎.Build(this, FollowupDelay(occurrence))
                : 波动炮P6.Build(this, FollowupDelay(occurrence)));
            return timeline;
        }

        private void AddArrows(SimTimeline timeline)
        {
            var waves = ArrowWaves(ArrowMode);
            for (var wave = 0; wave < waves.Length; wave++)
            {
                var name = $"Arrow {wave + 1}";
                var shots = waves[wave];
                foreach (var shot in shots)
                    if (shot.Step == 0)
                        timeline.At(wave * 天箭直线.Interval, () => shot.Cast(Scene), "Arrow line tell");

                timeline.At(天箭直线.Hit(wave), ResolveLines, name + " check");

                void ResolveLines()
                {
                    var hits = new List<int>();
                    foreach (var shot in shots)
                        hits.AddRange(shot.Resolve(Scene).Hits.Select(member => member.Slot));

                    if (hits.Count > 0)
                        Report(MechanicError.Fixed(name, Array.Empty<int>(), hits).WithAttribution(hits, "you walked into an arrow"));
                }
            }
        }

        /// <summary>内外两组相隔一轮起手。同轮按组别、起始侧以及先横后竖的顺序结算。</summary>
        internal static List<天箭直线.Shot>[] ArrowWaves(ArrowMode mode)
        {
            var waves = Enumerable.Range(0, mode == ArrowMode.InsideFirst ? 8 : 7)
                .Select(_ => new List<天箭直线.Shot>()).ToArray();
            for (var group = 0; group < 2; group++)
            {
                var inside = (mode == ArrowMode.InsideFirst) == (group == 0);
                foreach (var side in inside ? new[] { 0 } : new[] { -1, 1 })
                {
                    var horizontal = 天箭直线.Plan(side, horizontal: true);
                    var vertical = 天箭直线.Plan(side, horizontal: false);
                    for (var i = 0; i < horizontal.Count; i++)
                    {
                        var shots = waves[group + horizontal[i].Step];
                        shots.Add(horizontal[i]);
                        shots.Add(vertical[i]);
                    }
                }
            }
            return waves;
        }

        /// <summary>Side of the corner where everybody dodges the first arrows: 1 for south-east, -1 for south-west.</summary>
        private const int FirstSide = 1;

        // LPDU corners of the second arrows. East is +x, south is +y.
        private static readonly Vector2[] Corners =
        {
            new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1),
            new Vector2(-1, 1), new Vector2(1, 1), new Vector2(-1, -1), new Vector2(1, -1)
        };

        internal static double FollowupCast(P6Occurrence occurrence) => 天箭直线.Hit(3) + (occurrence == P6Occurrence.First ? 1.1 : 0);
        private static double FollowupDelay(P6Occurrence occurrence) => occurrence == P6Occurrence.First ? 8.1 : 11.3;
        internal static double FollowupHit(P6Occurrence occurrence) => FollowupCast(occurrence) + FollowupDelay(occurrence);
        internal static double BeamHit(int wave) => FollowupCast(P6Occurrence.Second) + 波动炮P6.BeamHit(wave);

        internal readonly struct RouteStep
        {
            internal readonly double Start, Arrival;
            internal readonly SimPosition Area;

            internal RouteStep(double start, double arrival, SimPosition area)
            {
                Start = start;
                Arrival = arrival;
                Area = area;
            }
        }

        /// <summary>A spot in the player's corner. Tanks and healers go beside the north-south line, DPS beside the east-west line.</summary>
        internal static SimPosition Spot(P6Occurrence occurrence, int slot, float beside, float along)
        {
            var corner = occurrence == P6Occurrence.First ? new Vector2(FirstSide, 1) : Corners[slot];
            return SimPosition.Ellipse(Center + corner * (slot < 4 ? new Vector2(beside, along) : new Vector2(along, beside)), 0.75f);
        }

        internal static RouteStep[] Route(ArrowMode mode, P6Occurrence occurrence, int slot)
        {
            // The tiles are 5 yalms wide. 3.1 beside the line leaves the most room for the second Wave Cannon beams (4 to each side):
            // the partner across the line and the one in the same corner are both at least 4.4 off, wherever the bots stand in their area.
            const float mid = 2.5f, inner = 7.5f, outer = 12.5f, line = 3.1f;
            var steps = new List<RouteStep>
            {
                new RouteStep(0, 天箭直线.Hit(0) - 0.5, Spot(occurrence, slot, inner, inner))
            };
            var first = occurrence == P6Occurrence.First;
            // Nothing is spread during the first arrows, so the DPS just stay on the corner.
            var stay = first && slot >= 4;
            var tank = first && slot < 2;

            void Add(int wave, float beside, float along, int? arriveWave = null)
            {
                // 判定前进入安全格即可，允许稍后走完格内剩余路程，给原生移动更新留出余量。
                steps.Add(new RouteStep(天箭直线.Hit(wave - 1) + 0.02, 天箭直线.Hit(arriveWave ?? wave) + 0.3,
                    Spot(occurrence, slot, beside, along)));
            }

            if (mode == ArrowMode.InsideFirst)
            {
                // In, wait, out, wait, sidestep, in.
                Add(1, mid, mid);
                // Two tiles in one go: past the inner one before the fourth lines, in place before the fifth.
                Add(3, stay ? outer : inner, outer, 4);
                if (!stay)
                    Add(5, line, outer);
                if (!tank)
                    Add(6, stay ? inner : line, inner);
            }
            else
            {
                // Out, wait, in, sidestep, in.
                Add(1, outer, outer);
                Add(3, inner, inner);
                Add(4, stay ? outer : line, outer);
                Add(5, stay ? inner : line, inner);
            }

            // The tanks leave for the busters as soon as the last lines near them are gone, through the middle and away from the party.
            // Inside first, the seventh lines sweep 10 to 15 yalms south. The four in the south wait for them, everybody else gathers after the second beams.
            var waitForArrow = first || mode == ArrowMode.InsideFirst && slot >= 2 && slot <= 5;
            var gather = tank ? 天箭直线.Hit(5) + 0.05 : waitForArrow ? 天箭直线.Hit(6) + 0.05 : BeamHit(1) + 0.02;
            var arrive = first ? FollowupHit(occurrence) - (tank ? 0.5 : 0.15) : BeamHit(1) + 3;
            steps.Add(new RouteStep(gather, arrive, FinalArea(occurrence, slot)));
            return steps.ToArray();
        }

        internal static SimPosition FinalArea(P6Occurrence occurrence, int slot)
        {
            if (occurrence == P6Occurrence.Second)
                return CannonStack(slot);
            if (slot < 2)
                return DiveTank(slot);
            return SimPosition.AnnularSector(Center, 12, (45 * FirstSide).Deg(), 1, 8.Deg());
        }

        /// <summary>两次波动炮都在正南挡枪。瞄准扇区边缘时，另一侧距中线最多 12 × sin(16°) ≈ 3.31 米。</summary>
        internal static SimPosition CannonStack(int slot)
            => SimPosition.AnnularSector(Center, slot < 2 ? 6 : 11, 0, 1, 8.Deg());

        /// <summary>First Cosmo Dive: MT north-west, OT north-east, inside the hitbox.</summary>
        private static SimPosition DiveTank(int slot)
            => SimPosition.Ellipse(Center + new Vector2(slot == 0 ? -6 : 6, -6), 1);

        /// <summary>
        /// Auto-attacks hit the top aggro and the furthest player. OT stands outside the hitbox, everybody else inside.
        /// MT north, the group south and OT near the B marker. After the first Cosmo Dive MT stays north-west and the group in its corner.
        /// OT stays within about 20 yalms of the healers, so party heals reach.
        /// </summary>
        internal static SimPosition AutoAttackSpot(int slot, int outerDps, bool afterDive)
        {
            if (slot == 0)
                return afterDive ? DiveTank(0) : SimPosition.Ellipse(Center - new Vector2(0, 6), 1.5f);
            if (slot == 1)
                return SimPosition.AnnularSector(Center, 15, ((afterDive ? 105 : 67.5) * FirstSide).Deg(), 0.5f, 4.Deg());
            return P6完整.GroupPosition(afterDive ? (45 * FirstSide).Deg() : 0, slot == outerDps);
        }
    }

    internal enum P6Occurrence
    {
        First = 1,
        Second
    }

    internal enum ArrowMode
    {
        [RandomEnum(OutsideFirst, InsideFirst)]
        Random,
        OutsideFirst,
        InsideFirst,
    }
}
