using Simulant.Content.U6b.ActionDefs;
using Simulant.Content.U6b.Mechanics;
using Simulant.Core.Environment;
using Simulant.Simulation;
using Simulant.Simulation.Checks;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using static Simulant.Content.U6b.Scene;
using static Simulant.Utils.Maths;

namespace Simulant.Content.U6b.Presets
{
    [PhaseSelectionOrder(6.2)]
    internal sealed class P62地火 : U6bPreset
    {
        public override string Name => "P6-2 Exaflares (Wave Cannon)";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 12, 28);
        public override PhaseData Phase => Scene.P6;
        public override string Description =>
            "Stack in the middle. After the first puddle go one marker away from the first exaflare, on the side where the others don't come up, then walk the way they came up. Bait six puddles.\n\n" +
            "First: go to your Wave Cannon spot. N T1, NE R2, E T2, SE M2, S H2, SW M1, W H1, NW R1. After both sets stack south with both tanks in front.\n\n" +
            "Second: one more step and in for the Cosmo Dive stack, T1 left and T2 right for the busters.";

        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            Choice(nameof(Occurrence), "Which exaflares", P6Occurrence.First,
                (P6Occurrence.First, "First, into Wave Cannon"),
                (P6Occurrence.Second, "Second, into Cosmo Dive")),
            Choice(nameof(Rotation), "Exaflare rotation", FlameRotation.Random,
                (FlameRotation.Random, "Random"),
                (FlameRotation.Clockwise, "Clockwise"),
                (FlameRotation.Counterclockwise, "Counterclockwise")),
        };

        internal P6Occurrence Occurrence { get; set; }
        internal FlameRotation Rotation { get; set; }

        // 四条长读条之间穿插三轮各八个黄圈和前三次地火推进。
        protected override int HelperCount => 32;

        private const double FirstCircle = 10.03;
        private const double LastBait = FirstCircle + 10 + 0.2;
        // The puddle before the last one is gone, then the last one.
        private const double TurnBack = FirstCircle + 8 + 3 + 0.05;
        private const double LastCircleGone = FirstCircle + 10 + 3 + 0.05;
        private const double CannonCast = 23.1;
        private const double CannonDelay = 11.2;
        private const double DiveCast = 18.15;
        private const double DiveDelay = 8.0;

        protected override void PrepareBosses() => Scene.PrepareP6Omega();

        internal override SimPosition InitialPartyPosition(int slot) => P61宇宙天箭.AutoAttackSpot(slot, Self == 7 ? 6 : 7, Occurrence == P6Occurrence.First);

        protected override void SetOpeningEnmity()
        {
            Scene.StartP6Combat();
            Scene.ApplyBrilliantLight();
            Scene.OmegaP6.FollowTopEnmity = EnmityFollowMode.FacingOnly;
            MoveAll(slot => Scene.Party[slot].Pos, Now, Now + StartDelay);
        }

        protected override void LoadSubPresetOptions(PresetConfiguration options)
            => Rotation = FlameRotation.Random.ResolveRandom(Random);

        internal override SimTimeline BuildExercise()
        {
            var end = Occurrence == P6Occurrence.First ? CannonCast + CannonDelay : DiveCast + DiveDelay;
            return new SimTimeline()
                .At(0, () => Scene.OmegaP6.BattleTalk(35830, 6000), "Unlimited Wave Cannon dialogue")
                .At(0, BuildMechanic(Occurrence))
                .At(end + 1, Complete, "Exaflares end");
        }

        /// <summary>四条地火每秒转过 45°，两次地火共用六轮黄圈引导，收尾分别接波动炮和宇宙龙炎。</summary>
        internal SimTimeline BuildMechanic(P6Occurrence occurrence)
        {
            var firstDir8 = Random.Next(8);
            var turn = Rotation == FlameRotation.Clockwise ? -1 : 1;
            var timeline = new SimTimeline();
            timeline.At(0, () => Scene.OmegaP6.Cast(Actions.波动炮_限制解除), "Unlimited Wave Cannon");
            for (var line = 0; line < 4; line++)
                timeline.At(line, 波动炮地火.Build(this, line, firstDir8 + line * turn));

            timeline.Repeat(FirstCircle, 2, 6, DropCircles, "Puddles under all eight");
            var first = firstDir8.DirToRad(8);
            AddBaits(timeline, first, turn);
            if (occurrence == P6Occurrence.First)
                AddCannon(timeline, firstDir8, turn);
            else
                // One more step past the last puddle.
                AddDive(timeline, first + turn * (Baits[Baits.Length - 1].Degrees + 38).Deg());
            return timeline;
        }

        /// <summary>各自锁定脚下位置，三秒后独立结算半径 6 米的黄圈。</summary>
        private void DropCircles(int wave)
        {
            foreach (var slot in AllSlots)
            {
                var name = $"Set {wave + 1}: puddle under {Roles[slot]}";
                Scene.NextDummy(Scene.Party[slot].JudgementPosition).Cast(Actions.波动炮_黄圈)
                    .OnHit(hit => Scene.Run(new AreaCheck(name, hit).RequireSlots().ReportTo(this, slot)));
            }
        }

        // Where to bait puddles 2 to 6. Degrees count from the first exaflare, positive the way the others come up.
        // LPDU goes one marker back, then walks a quarter turn in that direction.
        private static readonly (double Radius, int Degrees)[] Baits =
        {
            (8.5, -45), (17, -45), (16.7, -15), (16.3, 15), (16, 46)
        };

        private void AddBaits(SimTimeline timeline, double first, int turn)
        {
            timeline.At(0, () => MoveAll(SimPosition.Ellipse(Center, 1), (3.8, 8.8), FirstCircle + 0.2), "Stack in the middle");
            timeline.Repeat(FirstCircle + 0.2, 2, Baits.Length, MoveAfterBait, "Move after baiting a puddle");

            void MoveAfterBait(int wave)
            {
                var point = Baits[wave];
                var destination = Center + Polar(point.Radius, first + turn * point.Degrees.Deg());
                var arrive = FirstCircle + 2 * (wave + 1) - 0.3;
                MoveAll(SimPosition.Ellipse(destination, 1), arrive, DiveCast + DiveDelay + 1, urgent: true);
            }
        }

        private static readonly int[] SpreadDir8BySlot = { 0, 6, 2, 4, 3, 5, 1, 7 };

        /// <summary>From the last puddle straight to the clock spots, then south after both sets.</summary>
        private void AddCannon(SimTimeline timeline, int firstDir8, int turn)
        {
            var secondBeam = CannonCast + 波动炮P6.BeamHit(1);
            var gather = secondBeam + 0.02;
            var hit = CannonCast + CannonDelay;
            timeline.At(CannonCast, 波动炮P6.Build(this, CannonDelay));
            foreach (var slot in AllSlots)
            {
                var dir8 = SpreadDir8BySlot[slot];
                var spread = SimPosition.Ellipse(Center + PolarDir(10.25, dir8, 8), 1);
                var ahead = Mod((dir8 - firstDir8) * turn, 8, -4);
                // Three spots lie back past the puddle before, so those wait for it to go off.
                timeline.At(ahead <= 0 && ahead >= -2 ? TurnBack : LastBait, Go, "Wave Cannon spread");
                // The last puddle lies right on this spot: go one step past it and come back.
                if (ahead == 1)
                    timeline.At(LastCircleGone, Spread, "Wave Cannon spread behind the last puddle");

                void Go()
                {
                    if (ahead == 1)
                        Move(slot, SimPosition.Ellipse(Center + Polar(13, firstDir8.DirToRad(8) + turn * 90.Deg()), 1), LastCircleGone - 0.5, gather, urgent: true);
                    else
                        Spread();
                }

                void Spread() => Move(slot, spread, CannonCast + 波动炮P6.BeamHit(0) - 0.4, gather, urgent: true);
            }
            timeline.At(gather, () => MoveAll(P61宇宙天箭.CannonStack, secondBeam + 3, hit + 1), "Stack south for Wave Cannon");
        }

        /// <summary>六人沿当前方向向内分摊，双 T 分开引导近点，三组各隔 120°。</summary>
        private void AddDive(SimTimeline timeline, double groupHeading)
        {
            const double hit = DiveCast + DiveDelay;
            timeline.At(DiveCast, 宇宙龙炎.Build(this, DiveDelay));
            timeline.At(LastBait, Stack, "Group moves on for the Cosmo Dive stack");
            timeline.At(TurnBack, SplitTanks, "Tanks bait Cosmo Dive");

            void Stack()
            {
                // D1 在地火起读后 23.25 秒开近战 LB3，需要提前站定。
                var stack = SimPosition.Ellipse(Center + Polar(10.5, groupHeading), 1);
                for (var slot = 2; slot < 8; slot++)
                    Move(slot, stack, 22.95, hit + 1, urgent: true);
            }

            void SplitTanks()
            {
                for (var slot = 0; slot < 2; slot++)
                {
                    var heading = groupHeading + (slot == 0 ? -120 : 120).Deg();
                    Move(slot, SimPosition.Ellipse(Center + Polar(7.5, heading), 1), hit - 0.35, hit + 1, urgent: true);
                }
            }
        }
    }
}
