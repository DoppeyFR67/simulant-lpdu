using Simulant.Content.U7a.ActionDefs;
using Simulant.Content.U7a.EntityDefs;
using Simulant.Content.U7a.Mechanics;
using Simulant.Content.U7a.StatusDefs;
using Simulant.Core.Environment;
using Simulant.Simulation;
using Simulant.Simulation.Checks;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static Simulant.Utils.Maths;

namespace Simulant.Content.U7a.Presets
{
    internal enum PolarizingOrder
    {
        TMRH,
        THMR,
        TMRT
    }

    /// <summary>四轮光暗直线与余波按挡枪顺序换边，读条时锁定每侧最近的队员。</summary>
    [PhaseSelectionOrder(5.3)]
    internal sealed class P53星灵之剑 : U7aPreset
    {
        private const PolarizingOrder DefaultOrder = PolarizingOrder.TMRH;

        public override PhaseData Phase => Scene.P5;

        protected override SimActor PrepareBosses() => Scene.PreparePandora();

        public override string Name => "P5-3 Polarizing Strikes";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 11, 23);
        public override string Description => "Four rounds of left / right stacks. Take the front spot in the order you pick, go back to the middle to dodge the aftershocks, then change sides if you were in front, because of the resistance down.";

        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            U7aExerciseOptions.Direction(nameof(Facing), "Pandora faces"),
            Choice(nameof(Order), "Order in front", DefaultOrder,
                (PolarizingOrder.TMRH, "T, melee, ranged, H"),
                (PolarizingOrder.THMR, "T, H, melee, ranged"),
                (PolarizingOrder.TMRT, "T, melee, ranged, T"))
        };

        public ExerciseDirection Facing { get; set; }
        public PolarizingOrder Order { get; set; }

        private float? _lockedHeading;
        private float Heading => _lockedHeading ?? (float)Facing.DirToRad(8);

        protected override int HelperCount => 8;

        protected override SimPosition InitialPartyPosition(int slot) => InitialPosition(slot, Heading);

        protected override void LoadSubPresetOptions(PresetConfiguration options)
            => Order = options.Read(nameof(Order), DefaultOrder);

        protected override SimTimeline BuildExercise()
        {
            var timeline = new SimTimeline();
            timeline.At(0, PreparePractice, "Turn as set and place markers for the front players");
            timeline.At(0, BuildMechanic(1));
            timeline.At(27.1, Complete, "Polarizing Strikes ends");
            return timeline;
        }

        private const int RoundCount = 4;
        private const double RoundInterval = 4.645;
        private static double BossCastAt(int round) => round == 0 ? 0 : 8.675 + RoundInterval * (round - 1);
        private static double BeamCastAt(int round) => 6.598 + RoundInterval * round;
        private static double BeamHitAt(int round) => 7.096 + RoundInterval * round;
        private static double AftershockAt(int round) => 9.204 + RoundInterval * round;
        private static readonly ActionDef[] Beams = { Actions.光之波涛_直线, Actions.暗之波涛_直线 };
        private static readonly ActionDef[] Aftershocks = { Actions.光之波涛_余波, Actions.暗之波涛_余波 };
        private static readonly StatusDef[] ResistanceDown = { Statuses.光属性耐性大幅降低, Statuses.暗属性耐性大幅降低 };
        private static readonly string[] Colors = { "Light", "Darkness" };

        private readonly (int? Target, float Heading)[] _beams = new (int?, float)[2];

        private void PreparePractice()
        {
            _lockedHeading = (float)Facing.DirToRad(8);
            Scene.LockPandoraFacing();
            Scene.FacePandora(Heading);
            GameMarkers.PlaceWaymarks(WaymarkLayout.Center(100, 100).Rotate(Heading)
                .At("A", -5, 5).At("1", -7, 7).At("3", -9, 9)
                .At("B", 5, 5).At("2", 7, 7).At("4", 9, 9)
                .At("C", 0, 8).At("D", 0, 10.5));
        }

        // 所有挡枪顺序都由双坦在首轮挡枪。
        internal static SimPosition InitialPosition(int slot, float facing) => Stack(facing, slot & 1, slot < 2);

        internal SimTimeline BuildMechanic(int occurrence)
        {
            var timeline = new SimTimeline();
            timeline.At(0, StartStrikes, "Line up by Pandora's facing");
            for (var round = 0; round < RoundCount; round++)
                AddStrike(timeline, round);

            if (occurrence == 1)
            {
                timeline.At(19.279, () => ShowDialogue(41, Npcs.盖娅), "ShowDialogue Gaia: We'll get through this, Ryne!");
                timeline.At(24.286, () => ShowDialogue(42, Npcs.琳), "ShowDialogue Ryne: Yes, together!");
                timeline.At(25.784, 潘多拉普攻.Build(Scene));
            }
            timeline.At(22.599, 潘多拉普攻.Build(Scene));
            timeline.At(22.78, () => Scene.Pandora.FollowTopEnmity = EnmityFollowMode.FacingOnly, "Boss faces top aggro after Polarizing Strikes");
            return timeline;
        }

        private void StartStrikes()
        {
            // 单练已按选项转向，完整阶段在本轮开始时锁定潘多拉的实际朝向。
            if (!_lockedHeading.HasValue)
            {
                _lockedHeading = Scene.PandoraHeading;
                Scene.LockPandoraFacing();
            }
            MoveAll(slot => InitialPosition(slot, Heading), (2.5, BeamCastAt(0) - 0.35), BeamHitAt(0));
        }

        private void AddStrike(SimTimeline timeline, int round)
        {
            var action = round == 0 ? Actions.星灵之剑_首轮 : Actions.星灵之剑_后续;
            timeline.At(BossCastAt(round), () => Scene.Pandora.Cast(action, heading: Scene.PandoraHeading), $"Polarizing Strikes {round + 1} cast");
            timeline.At(BeamCastAt(round), CastBeams, $"Light / dark stacks {round + 1} lock on and cast");
            timeline.At(BeamHitAt(round), () => ResolveBeams(round), $"Light / dark stacks {round + 1}");
            timeline.At(AftershockAt(round), () => ResolveAftershocks(round), $"Light / dark aftershocks {round + 1}");
        }

        /// <summary>直线开始读条时选取本侧最近队员，锁定挡枪者和余波朝向。</summary>
        private void CastBeams()
        {
            var snapshot = Scene.Snapshot();
            for (var side = 0; side < Beams.Length; side++)
            {
                _beams[side] = SelectBeam(snapshot, side);
                Scene.NextDummy(Center, _beams[side].Heading).BeginCast(Beams[side]);
            }
        }

        private (int? Target, float Heading) SelectBeam(PartySnapshot snapshot, int side)
        {
            var closest = snapshot.Members.Where(member => Side(member.Position) == side)
                .OrderBy(member => Vector2.DistanceSquared(member.Position, Center))
                .Select(member => (PartyMemberSnapshot?)member).FirstOrDefault();
            var heading = closest.HasValue && closest.Value.Position != Center
                ? (float)Center.HeadingTo(closest.Value.Position) : (float)LineHeading(Heading, side);
            return (closest?.Slot, heading);
        }

        private void ResolveBeams(int round)
        {
            var light = BeamStack(round, 0);
            var dark = BeamStack(round, 1, light);
            var aftershock = AftershockAt(round);
            dark.Resolved = _ => MoveAll(Dodge, aftershock - 0.25, aftershock, true);
            Scene.Run(light);
            Scene.Run(dark);
        }

        /// <summary>按命中时的站位校验分摊，只有实际被击中的挡枪者获得对应耐性降低。</summary>
        private AreaCheck BeamStack(int round, int side, AreaCheck light = null)
        {
            var name = $"Set {round + 1}: Cruel Path of {Colors[side]}";
            var front = Front(round, side);
            var (target, heading) = _beams[side];
            var expected = Enumerable.Range(0, 8).Where(slot => Side(round, slot) == side).ToArray();
            int[] blocked = null;

            return new AreaCheck(name, Beams[side], Center)
            {
                Heading = heading,
                RequiredPlayers = 4,
                FailureSeverity = MechanicFailureSeverity.Warning,
                Rule = CheckStack,
                Visual = HitStack,
                Failed = ReportStack
            };

            bool HitByLight(int slot) => light != null && light.Result.Contains(slot);

            string CheckStack(IReadOnlyList<PartyMemberSnapshot> hits)
            {
                blocked = hits.Where(member => member.Actor.HasStatus(ResistanceDown[side]))
                    .Select(member => member.Slot).ToArray();
                if (hits.Any(member => HitByLight(member.Slot)))
                    return "Someone got hit by both the light and the dark line";
                if (blocked.Length != 0)
                    return "Someone joined a stack with resistance down for that element";
                return target == front ? null : "The wrong role was in front";
            }

            void HitStack(CheckResult result)
            {
                var caster = Scene.NextDummy(Center, heading);
                caster.Execute(Beams[side], heading: heading, result: result);
                if (target.HasValue && result.Contains(target.Value))
                    Scene.Party[target.Value].SetStatus(ResistanceDown[side], source: caster);
            }

            void ReportStack(CheckResult result)
            {
                var self = Self;
                var inLine = result.Contains(self);
                var ownBait = target != front && (target == self || front == self);
                var ownPosition = inLine
                    ? blocked.Contains(self) || HitByLight(self) || !expected.Contains(self) && result.Participants.Count > 4
                    : expected.Contains(self) && result.Participants.Count < 4;
                ReportSelf(result, result.DescribeBaitFailure(name, expected, front, target), ownBait || ownPosition);
            }
        }

        private void ResolveAftershocks(int round)
        {
            var dark = Aftershock(1);
            if (round + 1 < RoundCount)
                dark.Resolved = _ => MoveAll(slot => Stack(round + 1, slot),
                    BeamCastAt(round + 1) - 0.28, BeamHitAt(round + 1), true);
            Scene.Run(Aftershock(0));
            Scene.Run(dark);

            AreaCheck Aftershock(int side)
            {
                var name = $"Set {round + 1}: Cruel Path of {Colors[side]} aftershock";
                return Avoid(name, Aftershocks[side], Center, _beams[side].Heading,
                    severity: MechanicFailureSeverity.Warning);
            }
        }

        internal int Side(int round, int slot)
        {
            var first = FirstBait(slot);
            return (slot & 1) ^ (round > first ? 1 : 0);
        }

        internal int Front(int round, int side)
            => Enumerable.Range(0, 8).First(slot => Side(round, slot) == side &&
                (FirstBait(slot) == round || (Order == PolarizingOrder.TMRT && round == 3 && slot < 2)));

        internal int Side(Vector2 position)
            => (position - Center).Project(Heading).Right < 0 ? 0 : 1;

        private static double LineHeading(float facing, int side) => facing + (side == 0 ? 135 : -135).Deg();

        internal SimPosition Stack(int round, int slot)
        {
            var side = Side(round, slot);
            return Stack(Heading, side, Front(round, side) == slot);
        }

        // 两个径向区间不相交。最外侧队员与挡枪者角度最多相差 14°，仍在宽 6 米的直线内。
        private static SimPosition Stack(float facing, int side, bool front)
            => SimPosition.AnnularSector(Center, front ? 5.65f : 9.9f, LineHeading(facing, side), front ? 0.65f : 1.1f, 7.Deg());

        internal SimPosition Dodge(int slot)
            => SimPosition.AnnularSector(Center, slot < 4 ? 8.3f : 10.5f, Heading + π, 1.1f, 9.Deg());

        private int FirstBait(int slot)
        {
            var role = slot / 2;
            if (Order == PolarizingOrder.THMR || role == 0)
                return role;
            if (role == 1)
                return Order == PolarizingOrder.TMRT ? 4 : 3;
            return role - 1;
        }
    }
}
