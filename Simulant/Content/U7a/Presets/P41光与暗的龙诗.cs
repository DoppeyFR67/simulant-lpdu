using Simulant.Content.U7a.ActionDefs;
using Simulant.Content.U7a.Mechanics;
using Simulant.Content.U7a.StatusDefs;
using Simulant.Core.Environment;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Checks;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using Simulant.Simulation;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System;
using static Simulant.Utils.Maths;

namespace Simulant.Content.U7a.Presets
{
    internal enum DarklitSolution
    {
        RopeTHMR, RopeHTMR, RopeHTRM
    }

    internal enum DiagonalSwap
    {
        Main, Anti
    }

    internal enum SideSwap
    {
        Left, Right
    }

    internal enum SomberDanceBait
    {
        MTInvulnerable, STInvulnerable, MTThenST, STThenMT
    }

    internal enum DarklitDebuff
    {
        // 连线、无线各四人，其中各一人带水；按实际人数分布随机自身点名。
        [RandomEnum(ChainWater, Chain, Chain, Chain, ProteanWater, Protean, Protean, Protean)]
        Random,
        ChainWater, Chain, ProteanWater, Protean
    }

    internal enum WingSide
    {
        [RandomEnum(Left, Right)]
        Random,
        Left, Right
    }

    internal enum RopeShape
    {
        Butterfly, Square, Hourglass
    }

    [PhaseSelectionOrder(4.1)]
    internal sealed class P41光与暗的龙诗 : U7aPreset
    {
        public override string Name => "P4-1 Darklit Dragonsong";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 11, 16);
        public override PhaseData Phase => Scene.P4;
        public override string Description => "Tethers, the two towers, the cones on the closest players, Spirit Taker, half-room cleave with stacks, then Somber Dance (furthest first, then closest). Tanks can use their job's invuln from the hotbar.";
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            Choice(nameof(Solution), "Strat", DarklitSolution.RopeTHMR,
                (DarklitSolution.RopeTHMR, "CN (T1 T2 H1 H2 / M1 M2 R1 R2)"),
                (DarklitSolution.RopeHTMR, "JP (H1 H2 T1 T2 / M1 M2 R1 R2)"),
                (DarklitSolution.RopeHTRM, "NA (H1 H2 T1 T2 / R1 R2 M1 M2)")),
            Choice(nameof(HourglassSwap), "Hourglass swap", DiagonalSwap.Anti,
                (DiagonalSwap.Main, "Top left with bottom right"),
                (DiagonalSwap.Anti, "Top right with bottom left (CN / JP / NA)")),
            Choice(nameof(SquareSwap), "Box swap", SideSwap.Left,
                (SideSwap.Left, "Left side (top left, bottom left), CN"),
                (SideSwap.Right, "Right side (top right, bottom right), NA / JP")),
            Choice(nameof(TankBait), "Tank for the jump bait", SomberDanceBait.MTInvulnerable,
                (SomberDanceBait.MTInvulnerable, "T1 invulns both"),
                (SomberDanceBait.STInvulnerable, "T2 invulns both"),
                (SomberDanceBait.MTThenST, "T1 → T2"),
                (SomberDanceBait.STThenMT, "T2 → T1")),
            Choice(nameof(Initial), "Your first marker", DarklitDebuff.Random,
                (DarklitDebuff.Random, "Fully random"),
                (DarklitDebuff.ChainWater, "Tether + water stack"),
                (DarklitDebuff.Chain, "Tether, no water stack"),
                (DarklitDebuff.ProteanWater, "No tether + water stack"),
                (DarklitDebuff.Protean, "No tether, no water stack")),
            Choice(nameof(Wing), "Hallowed Wings", WingSide.Random,
                (WingSide.Random, "Random"),
                (WingSide.Left, "Hits left (right is safe)"),
                (WingSide.Right, "Hits right (left is safe)")),
            U7aExerciseOptions.FastOpeningOption()
        };

        public DarklitSolution Solution { get; set; }
        public DiagonalSwap HourglassSwap { get; set; }
        public SideSwap SquareSwap { get; set; }
        public SomberDanceBait TankBait { get; set; }
        public DarklitDebuff Initial { get; set; }
        public WingSide Wing { get; set; }
        public bool FastOpening { get; set; }
        protected override SimActor PrepareBosses() => Scene.PrepareDarklit();
        protected override int HelperCount => 11;
        protected override double OpeningLeadIn => FastOpening ? -3.7 : 0;
        private const int TowerPlayers = 2;
        private readonly int[] _towerStates = { -1, -1 };

        protected override void PrepareExercise() => AssignPositions(Self, Initial, Solution, HourglassSwap,
            SquareSwap, TankBait, Wing, Random);

        protected override void SetOpeningEnmity()
        {
            Scene.SetCombatTarget(Scene.ShivaP4);
            Scene.EntityManager.SetSecondaryBossEnmity(Scene.OracleP4);
        }

        private void CastOpening()
        {
            Scene.OracleP4.FaceNetwork(0);
            Scene.ShivaP4.FaceNetwork(πf);
            var dark = Actions.光与暗的龙诗_暗;
            var light = Actions.光与暗的龙诗_光;
            if (FastOpening)
            {
                dark = dark.Duration(1);
                light = light.Duration(1);
            }
            Scene.OracleP4.Cast(dark);
            Scene.ShivaP4.Cast(light);
            foreach (var slot in Waters)
                Icon(slot, 62);
            MoveAll(InitialPosition, (2.5, 5.4), 5.8);
        }

        protected override SimTimeline BuildExercise()
        {
            var timeline = new SimTimeline();
            timeline.At(0, () => ShowDialogue(6, Scene.ShivaP4), "ShowDialogue Usurper of Frost: I shall weave a new Dragonsong!");
            timeline.At(0, CastOpening, "Both Darklit Dragonsong casts");
            timeline.At(5, () =>
            {
                foreach (var slot in Waters)
                    延迟咏唱.ApplyDarkWater(this, slot, 19.1f, 14.015f, ResolveWater);
            }, "Two Dark Water III stacks");
            timeline.At(5.79, () =>
            {
                for (var i = 0; i < 8; i++)
                    Status(i, Statuses.过量光.Duration(600), 3);
                Tethers(110);
                MoveAll(TowerOrBait, (9.9, 14.9), 17.15);
            }, "Refulgent Chain tethers, swaps and towers");
            timeline.At(7.956, () => ShowDialogue(7, Scene.GaiaPhantom), "ShowDialogue vision of Gaia: I told you it would make a great necklace.");
            timeline.At(8.06, () =>
            {
                Scene.PlayMapEffect(0x2A, 2);
                Scene.PlayMapEffect(0x2B, 2);
                Scene.PlayMapEffect(0x2C, 1);
                Scene.PlayMapEffect(0x2D, 1);
                Poll(0.1, RefreshTowerPreview, "Update the tower counts");
            }, "Tower and Path of Light arena tell");
            timeline.At(16.1, () =>
            {
                Scene.PlayMapEffect(0x2A, 8);
                Scene.PlayMapEffect(0x2B, 8);
            }, "Tower arena tell ends");
            timeline.At(8.13, () => Scene.ShivaP4.Cast(Actions.光之波动_双塔读条), "Path of Light cast and tower tell");
            timeline.At(12.76, () => Tethers(111), "Tethers become Curse of Everlasting Light");
            timeline.At(12.962, () => ShowDialogue(8, Scene.RynePhantom), "ShowDialogue vision of Ryne: Ohhh...it's beautiful! I think it'll really suit you!");
            timeline.At(16.2, ResolveTowers, "North and south 2-player towers");
            timeline.At(16.2, 碎灵一击.Build(this));
            timeline.At(17.04, ResolveProteans, "Four Path of Light cones on the closest players");
            timeline.At(17.15, () => MoveAll(Spread, 19.15, 20.55, true), "Back off and spread, away from the north crystal");
            timeline.At(18.951, () => ShowDialogue(9, Scene.GaiaPhantom), "ShowDialogue vision of Gaia: Me? But I thought you should have it...");
            timeline.At(19.3, () => Scene.ShivaP4.BeginCastUntargeted(WingAction, new Vector3(WingOrigin, 0), πf), "Hallowed Wings cleave");
            timeline.At(20.55, () =>
            {
                var safeDistance = Scene.Crystal.HitboxRadius + Actions.黑暗狂水_分摊.Row.EffectRange;
                MoveAll(slot => Stack(slot, Scene.Crystal.Pos, safeDistance), (22.3, 23.55), 24.3);
            }, "Cross to the safe half, 4-player stacks north and south");
            timeline.At(22.35, () => Scene.OracleP4.CastUntargeted(Actions.真夜舞蹈_读条), "Somber Dance cast");
            timeline.At(24.2, () => Scene.Run(AvoidGround("Hallowed Wings", WingAction, WingOrigin, πf, Scene.ShivaP4)), "Hallowed Wings hits");
            timeline.At(24.35, () => MoveAll(FirstBait, (26, 27.25), 27.9), "Chosen tank baits the far tankbuster");
            timeline.At(26.3, () =>
            {
                if (NeedsInvulnerability && FirstTank != Self)
                    Scene.Party[FirstTank].UseInvulnerability();
            }, "Bot tank uses its invuln");
            timeline.At(27.3, () =>
            {
                foreach (var slot in Cycle)
                {
                    Scene.Party[slot].CancelTether();
                    ClearStatus(slot, Statuses.光之束缚);
                }
                for (var slot = 0; slot < 8; slot++)
                    ClearStatus(slot, Statuses.过量光);
            }, "Refulgent Chain ends");
            timeline.At(27.78, () => ResolveDance(false), "Somber Dance far tankbuster");
            timeline.At(31.02, () => ResolveDance(true), "Somber Dance close tankbuster");
            timeline.At(33, Complete, "Darklit Dragonsong done");
            return timeline;
        }

        private void ResolveWater(SimActor holder)
        {
            var target = Scene.Party.IndexOf(holder);
            Scene.Run(延迟咏唱.DarkWater(this, Roles[target] + "'s Dark Water III", target, Group(Quadrants[target])));
        }

        private bool RefreshTowerPreview()
        {
            if (Now >= 16.1)
                return false;
            var snapshot = Scene.Snapshot();
            var area = Actions.侵蚀光.Area;
            for (var tower = 0; tower < 2; tower++)
            {
                var state = snapshot.InArea(area, Tower(tower)).Count == TowerPlayers ? 0x80 : 0x20;
                if (_towerStates[tower] != state)
                {
                    Scene.PlayMapEffect((uint)(0x2A + tower), (ushort)state);
                    _towerStates[tower] = state;
                }
            }
            return true;
        }

        private void Tethers(uint id)
        {
            for (var index = 0; index < 4; index++)
            {
                var slot = Cycle[index];
                Scene.Party[slot].CancelTether();
                if (id == 111)
                    ClearStatus(slot, Statuses.光之锁);
                Status(slot, id == 110 ? Statuses.光之锁 : Statuses.光之束缚);
                Scene.Party[slot].TetherTo(Scene.Party[Cycle[(index + 1) % 4]], id);
            }
        }

        private void ResolveTowers()
        {
            for (var half = 0; half < 2; half++)
            {
                var expected = Soakers.Skip(half * TowerPlayers).Take(TowerPlayers).ToArray();
                var point = Tower(half);
                Scene.Run(new AreaCheck(half == 0 ? "North 2-player tower" : "South 2-player tower", Actions.侵蚀光, point)
                {
                    RequiredPlayers = TowerPlayers,
                    Rule = members => members.Any(p => !Cycle.Contains(p.Slot)) ? "Players without a tether should not take towers" : null,
                    Failed = result => ReportSelfMismatch(result, "2-player tower", expected)
                }.FromDummy(Scene));
            }
        }

        private void ResolveProteans()
        {
            foreach (var target in Scene.Snapshot().Nearest(Center, 4))
            {
                var bait = Bait(Roles[target.Slot] + "'s Path of Light bait", Actions.光之波动_引导, Center, target);
                bait.Rule = _ => Cycle.Contains(target.Slot) ? "Tethered players should not bait Path of Light" : null;
                Scene.Run(bait);
            }
        }

        private void ResolveDance(bool second)
        {
            var snapshot = Scene.Snapshot();
            var target = second ? snapshot.Nearest(Scene.OracleP4.Pos).Value.Slot :
                snapshot.Members.OrderByDescending(p => Vector2.DistanceSquared(p.Position, Scene.OracleP4.Pos)).First().Slot;
            var expected = second ? SecondTank : FirstTank;
            var targetPosition = snapshot.Get(target).Position;
            var landing = JumpLanding(Scene.OracleP4, targetPosition);
            var heading = (float)Scene.OracleP4.Pos.HeadingTo(targetPosition);
            var actor = Scene.Party[target];
            var repeated = second && actor.HasStatus(Statuses.暗属性耐性大幅降低) && !actor.JudgementInvulnerable;
            var action = second ? Actions.真夜舞蹈_最近 : Actions.真夜舞蹈_最远;
            var name = second ? "Somber Dance close tankbuster" : "Somber Dance far tankbuster";
            Scene.OracleP4.ActorMove(Scene.OracleP4.Pos3D, heading, 0);
            var check = new AreaCheck(name, action, centerSlot: target)
            {
                MaxPlayers = 1,
                Rule = _ => target != expected ? "The wrong player baited the jump" :
                    repeated ? "Two tankbusters in a row on the same tank need an invuln" : null,
                Failed = result => ReportSelf(result, result.DescribeFailure(name, new[] { expected }, target),
                    target == Self || expected == Self || result.Contains(Self), "your bait spot or invuln timing was off")
            }.From(Scene.OracleP4, actor, heading);
            check.Visual += Jump;
            Scene.Run(snapshot, ProtectCrystal(check, target));
            if (!second)
                MoveAll(slot => SecondBait(slot, landing), 30.3, 31.2, true);

            void Jump(CheckResult result)
            {
                // 真夜舞蹈波及队员时，模拟沿用碎灵一击的击退距离和速度。
                SimKnockback.Resolve(Scheduler, result.HitActors, KnockbackEffect.RadialFromRow(targetPosition, SpiritTakerKnockbackRow),
                    movementAt: Scheduler.ElapsedSeconds + 1.05, exclude: actor,
                    beforeMovement: () => Scene.OracleP4.ActorMove(new Vector3(landing, 0), heading, 0), name: "Somber Dance landing and knockback");
                Status(target, Statuses.暗属性耐性大幅降低.Duration(10).Delay(0));
            }
        }

        internal int[] Cycle;
        internal int[] Waters;
        // 均按左上、右上、左下、右下排列。
        internal int[] Soakers;
        internal int[] Baiters;
        internal readonly int[] Quadrants = new int[8];
        internal int[] Priority;
        internal int FirstTank;
        internal int SecondTank;
        internal bool NeedsInvulnerability;
        internal bool RightSafe;
        internal RopeShape Shape;
        private int[] _lineup;
        internal ActionDef WingAction => RightSafe ? Actions.神圣之翼_左 : Actions.神圣之翼_右;
        // 半场刀读条包中的技能坐标；希瓦本体始终留在场中。
        internal Vector2 WingOrigin => Center + new Vector2(RightSafe ? -20 : 20, 40);

        internal void AssignPositions(int self, DarklitDebuff initial, DarklitSolution solution, DiagonalSwap diagonal,
            SideSwap side, SomberDanceBait tanks, WingSide wing, Random random)
        {
            initial = initial.ResolveRandom(random);
            var chained = initial == DarklitDebuff.Chain || initial == DarklitDebuff.ChainWater;
            var water = initial == DarklitDebuff.ChainWater || initial == DarklitDebuff.ProteanWater;
            int[] Pick(int start, int count, int take)
            {
                var candidates = Enumerable.Range(start, count).Where(i => i != self).OrderBy(_ => random.Next()).ToList();
                if (chained && self >= start && self < start + count)
                    candidates.Insert(0, self);
                return candidates.Take(take).ToArray();
            }
            // 连线固定一坦、一奶、两名输出；分摊各点一名连线和无连线玩家。
            Cycle = Pick(0, 2, 1).Concat(Pick(2, 2, 1)).Concat(Pick(4, 4, 2)).OrderBy(_ => random.Next()).ToArray();
            var unchained = Enumerable.Range(0, 8).Where(i => !Cycle.Contains(i)).ToArray();
            Waters = new[]
            {
                chained && water ? self : Cycle.Where(i => i != self).OrderBy(_ => random.Next()).First(),
                !chained && water ? self : unchained.Where(i => i != self).OrderBy(_ => random.Next()).First()
            };
            Priority = solution == DarklitSolution.RopeHTMR ? new[] { 2, 3, 0, 1, 4, 5, 6, 7 } :
                solution == DarklitSolution.RopeHTRM ? new[] { 2, 3, 0, 1, 6, 7, 4, 5 } : Enumerable.Range(0, 8).ToArray();
            _lineup = Enumerable.Range(0, 8).OrderBy(i => Priority[i]).ToArray();
            var anchor = Cycle.OrderBy(i => Priority[i]).First();
            var offset = Array.IndexOf(Cycle, anchor);
            var ring = Enumerable.Range(0, 4).Select(i => Cycle[(offset + i) % 4]).ToArray();
            if (Priority[ring[1]] > Priority[ring[3]])
                ring = new[] { ring[0], ring[3], ring[2], ring[1] };
            Shape = Priority[ring[1]] > Priority[ring[2]] ? RopeShape.Butterfly :
                Priority[ring[2]] > Priority[ring[3]] ? RopeShape.Square : RopeShape.Hourglass;
            int[] mapping;
            if (Shape == RopeShape.Butterfly)
                mapping = new[] { 0, 2, 1, 3 };
            else if (Shape == RopeShape.Square)
                mapping = side == SideSwap.Left ? new[] { 3, 1, 0, 2 } : new[] { 0, 2, 3, 1 };
            else
                mapping = diagonal == DiagonalSwap.Main ? new[] { 3, 1, 2, 0 } : new[] { 0, 2, 1, 3 };
            Soakers = mapping.Select(i => ring[i]).ToArray();
            Baiters = _lineup.Where(i => !Cycle.Contains(i)).ToArray();
            var waterQuadrant = Array.IndexOf(Baiters, Waters[1]);
            if ((Array.IndexOf(Soakers, Waters[0]) < 2) == (waterQuadrant < 2))
                (Baiters[waterQuadrant], Baiters[waterQuadrant ^ 2]) = (Baiters[waterQuadrant ^ 2], Baiters[waterQuadrant]);
            for (var i = 0; i < 4; i++)
            {
                Quadrants[Soakers[i]] = i;
                Quadrants[Baiters[i]] = i;
            }
            FirstTank = tanks == SomberDanceBait.STInvulnerable || tanks == SomberDanceBait.STThenMT ? 1 : 0;
            SecondTank = tanks == SomberDanceBait.MTThenST ? 1 : tanks == SomberDanceBait.STThenMT ? 0 : FirstTank;
            NeedsInvulnerability = FirstTank == SecondTank;
            RightSafe = wing.ResolveRandom(random) == WingSide.Left;
        }

        internal int[] Group(int quadrant) => Enumerable.Range(0, 8).Where(i => Quadrants[i] / 2 == quadrant / 2).ToArray();
        internal Vector2 Tower(int northSouth) => Center + new Vector2(0, northSouth == 0 ? -8 : 8);
        internal SimPosition InitialPosition(int slot)
        {
            var index = Array.IndexOf(_lineup, slot);
            return SimPosition.Ellipse(Center + new Vector2((index % 4 - 1.5f) * 2.5f, index < 4 ? -5 : 5), 0.5f);
        }

        internal SimPosition TowerOrBait(int slot)
        {
            var quadrant = Quadrants[slot];
            var signX = quadrant % 2 == 0 ? -1 : 1;
            var signY = quadrant < 2 ? -1 : 1;
            return SimPosition.Ellipse(Center + (Cycle.Contains(slot) ? new Vector2(signX * 2, signY * 10)
                : new Vector2(signX * 4.53154f, signY * 2.11309f)), Cycle.Contains(slot) ? 0.45f : 0.12f);
        }

        internal SimPosition Spread(int slot)
        {
            var q = Quadrants[slot];
            var x = (q % 2 == 0 ? -1 : 1) * (Cycle.Contains(slot) ? 3.4f : 8.2f);
            var y = (q < 2 ? -1 : 1) * (Cycle.Contains(slot) ? q < 2 ? 7.1f : 8.2f : 3.4f);
            return SimPosition.Ellipse(Center + new Vector2(x, y), 0.25f);
        }

        internal SimPosition Stack(int slot, Vector2 crystal, float safeDistance)
        {
            if (Quadrants[slot] >= 2)
                return SimPosition.Ellipse(Center + new Vector2(RightSafe ? 2.5f : -2.5f, 9), 2);

            // 北侧点名者必须比队友更靠场中；跟着队友站位会使分摊波及水晶。
            var targeted = Waters.Contains(slot);
            return SimPosition.AnnularSector(crystal, safeDistance + (targeted ? 1.05f : -1),
                (RightSafe ? 15 : -15).Deg(), targeted ? 0.95f : 1, (targeted ? 5 : 13).Deg());
        }
        internal SimPosition FirstBait(int slot) => SimPosition.Ellipse(Center +
            (slot == FirstTank ? new Vector2(RightSafe ? 15 : -15, 11) : new Vector2(RightSafe ? 2 : -2, 0)), 0.45f);
        internal SimPosition SecondBait(int slot, Vector2 landing) => SimPosition.Ellipse(
            slot == SecondTank ? landing + Vector2.Normalize(Center - landing) * 1.5f : Center, slot == SecondTank ? 0.3f : 1.1f);
    }
}
