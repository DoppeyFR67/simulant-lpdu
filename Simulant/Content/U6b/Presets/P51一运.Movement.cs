using Simulant.Simulation.Geometry;
using Simulant.Simulation.Timeline;
using System;
using System.Linq;
using static Simulant.Content.U6b.Scene;
using static Simulant.Utils.Maths;

namespace Simulant.Content.U6b.Presets
{
    /// <summary>LPDU "Blues to Beetle". The eye is north, so the beetle is west and Final Omega is east.</summary>
    internal sealed partial class P51一运
    {
        // The last world jump is at 54.15. The vuln is gone at 59.15, then the last green tether can break.
        private const double ApproachAt = 54.25;
        private const double ReturnAt = 58.7;
        private const double BreakAt = 59.4;

        // Waymarks are 13 yalms out.
        private const double Waymark = 13;

        /// <summary>The half the boss screen does not hit: 1 is south, -1 is north.</summary>
        private int SafeSide => Monitor == Side.Right ? 1 : -1;

        /// <summary>The half Swivel Cannon does not hit: 1 is south, -1 is north.</summary>
        private int WorldSide => Sweep == Side.Right ? -1 : 1;

        private int DistantHolder => _lineSlots[2];
        private int NearHolder => _lineSlots[0];

        private void BuildMovement(SimTimeline timeline)
        {
            timeline.At(AutoMark ? 8.2 : 8.85, SpreadForFists, "Eye is north: blues west, greens east");
            timeline.At(16.4, PairFists, "Same colour fists: short blues or inner greens swap sides");
            timeline.At(26.35, JoinBlue, "Long blue tether breaks, join your fist partner");
            timeline.At(28.4, BaitArms, "Leave the fists, bait the shield and the six arms");
            timeline.At(33.85, SpreadForMonitors, "Monitor spread and Pile Pitch stack");
            timeline.At(36.9, WidenSafeSide, "Greens on the player's screen side go to the wall");
            timeline.At(37.85, FaceScreen, "Monitor player turns");
            timeline.At(41.65, SpreadForWorld, "Swivel Cannon safe side");
            timeline.At(46.25, JoinGreen, "Inner green tether breaks and baits Near World");
            timeline.At(ApproachAt, ApproachRing, "Outer green tether walks in");
            timeline.At(ReturnAt, ReturnToCenter, "The other six go back to the middle one by one");
            timeline.At(BreakAt, BreakGreen, "Outer green tether breaks in the middle");
        }

        private SimPosition Spot(double x, double y, float radius, float? vertical = null)
            => SimPosition.Ellipse(Point(x, y), radius, vertical, _east);

        private static bool IsBlue(int index) => index < 4;
        private static bool IsShortBlue(int index) => index == 2 || index == 3;
        private static bool IsInnerGreen(int index) => index == 4 || index == 5;

        private static int InitialSide(int index) => index % 2 == 0 ? -1 : 1;

        /// <summary>
        /// Two fists of the same colour on one side: the short blue pair or the inner green pair swaps sides.
        /// Everybody keeps that side until Swivel Cannon.
        /// </summary>
        private int FistSide(int index)
        {
            var side = InitialSide(index);
            var pair = IsBlue(index) ? 0 : 4;
            var swap = _blueFist[_order[pair]] == _blueFist[_order[pair + 2]];
            return swap && (IsShortBlue(index) || IsInnerGreen(index)) ? -side : side;
        }

        private void SpreadForFists()
        {
            ReadLineOrder();
            for (var i = 0; i < 8; i++)
                Move(_order[i], LineupSpot(i), (11.8, 14.8), i < 2 ? 26.35 : 16.4);
        }

        /// <summary>Marks set by others only count when they keep every tether pair together.</summary>
        private void ReadLineOrder()
        {
            var marks = ReadEnergyGroup();
            if (marks == null)
                return;
            for (var i = 0; i < 8; i += 2)
            {
                var line = Array.IndexOf(_lineSlots, marks[i]);
                if (line < 4 != IsBlue(i) || _lineSlots[line ^ 1] != marks[i + 1])
                    return;
            }
            _order = marks;
        }

        /// <summary>The long blue pair is more than 9 yalms apart and snaps by itself, the short pair is not.</summary>
        private SimPosition LineupSpot(int index)
        {
            var side = InitialSide(index);
            if (IsBlue(index))
                return IsShortBlue(index) ? Spot(-9.2, 3.7 * side, 0.45f) : Spot(-11.4, 6.8 * side, 0.45f);
            return IsInnerGreen(index) ? Spot(9.3, 10.2 * side, 0.5f) : Spot(11.8, 10.3 * side, 0.5f);
        }

        private void PairFists()
        {
            for (var i = 2; i < 8; i++)
                Move(_order[i], FistSpot(i), (18.5, 19.5), 28.4);
        }

        private void JoinBlue()
        {
            for (var i = 0; i < 2; i++)
                Move(_order[i], FistSpot(i), 27.6, 28.4, urgent: true);
        }

        /// <summary>The two fists of a side have to land less than 2 yalms apart, outside the 16 yalm wide eye laser.</summary>
        private SimPosition FistSpot(int index)
        {
            var side = FistSide(index);
            if (IsBlue(index))
                return IsShortBlue(index) ? Spot(-9.2, 3.5 * side, 0.4f) : Spot(-10, 4.2 * side, 0.35f);
            return IsInnerGreen(index) ? Spot(10.2, 10.2 * side, 0.4f) : Spot(11.1, 10.3 * side, 0.4f);
        }

        private void BaitArms()
        {
            for (var i = 0; i < 8; i++)
                Move(_order[i], BaitSpot(i), 32.5, 33.85, urgent: true);
        }

        /// <summary>
        /// The short blues break their tether on the way and bait the shield north and south of the middle.
        /// Long blues take the two arms beside the beetle, inner greens north and south, outer greens the two beside Final Omega.
        /// Hug the arm on the side it turns away from, so the lasers leave the arena.
        /// </summary>
        private SimPosition BaitSpot(int index)
        {
            var north = FistSide(index) < 0;
            if (IsShortBlue(index))
                return Spot(0, north ? -5.6 : 5.6, 0.8f);

            // Arms are counted clockwise from the eye.
            var arm = IsBlue(index) ? (north ? 5 : 4) : IsInnerGreen(index) ? (north ? 0 : 3) : (north ? 1 : 2);
            // The first lasers of the west arms must stay clear of the shield target in front of the beetle.
            var halfAngle = arm == 4 || arm == 5 ? 5 : 8;
            var angle = ArmAngle(arm) - _turns[arm] * (90 + 9 + halfAngle).Deg();
            return SimPosition.AnnularSector(ArmPosition(arm), 2.5f, angle, 1.5f, halfAngle.Deg());
        }

        /// <summary>One inner and one outer green stand on each side. The boss screen hits one side, the player's screen the other.</summary>
        private (int[] Boss, int[] Player) MonitorTargets()
        {
            var inner = FistSide(4) == SafeSide ? 5 : 4;
            var outer = FistSide(6) == SafeSide ? 7 : 6;
            return (new[] { _order[inner], _order[outer] }, new[] { _order[inner ^ 1], _order[outer ^ 1] });
        }

        private void SpreadForMonitors()
        {
            for (var i = 4; i < 8; i++)
                Move(_order[i], MonitorSpot(i), 36.8, HoldGreen(i), urgent: true);
            for (var i = 0; i < 4; i++)
                Move(_order[i], StackSpot(_order[i]), 37.55, 41.65, urgent: true);
        }

        private static double HoldGreen(int index) => IsInnerGreen(index) ? 46.25 : 41.65;

        /// <summary>Inner greens go to the two waymarks beside the beetle, outer greens to the two beside Final Omega.</summary>
        private SimPosition MonitorSpot(int index)
        {
            var diagonal = Waymark / Math.Sqrt(2);
            return Spot(IsInnerGreen(index) ? -diagonal : diagonal, FistSide(index) * diagonal, 0.8f);
        }

        /// <summary>The arms have turned away by now. Farther out, the player's screen cannot splash the monitor player.</summary>
        private void WidenSafeSide()
        {
            for (var i = 4; i < 8; i++)
                if (FistSide(i) == SafeSide)
                    Move(_order[i], SafeWallSpot(i), 38.3, HoldGreen(i), urgent: true);
        }

        private SimPosition SafeWallSpot(int index)
            => Spot(IsInnerGreen(index) ? -10.2 : 10.2, 15 * SafeSide, 0.7f);

        /// <summary>
        /// Three blues stack a step to the safe side of the middle, the monitor player at the edge of that stack.
        /// Whoever got the shield goes out towards the beetle.
        /// </summary>
        private SimPosition StackSpot(int slot)
        {
            var screen = slot == _screen;
            if (slot == _shield)
                return screen ? Spot(-12.6, SafeSide * 4, 1.25f, 0.6f) : Spot(-12.6, SafeSide * 1.25, 1.3f, 0.85f);
            return screen ? Spot(0, SafeSide * 4, 1.6f, 0.85f) : Spot(0, SafeSide * 1.25, 1.9f, 0.8f);
        }

        /// <summary>The player's screen covers the side the boss does not. The bot stops turning to the boss for that moment.</summary>
        private void FaceScreen()
        {
            if (_screen == Self)
                return;
            var heading = _screenRight == (Monitor == Side.Right) ? _east : _east + π;
            var offset = (MovementRandom.NextDouble() * 2 - 1) * 2.5.Deg();
            var holder = Scene.Party[_screen];
            holder.SuspendBehavior(1.3);
            holder.ActorMove(holder.Pos3D, (float)NormalizeRad(heading + offset), 0);
        }

        /// <summary>A spot at the wall, in degrees from relative east towards the safe side.</summary>
        private SimPosition WorldEdge(double degrees, double halfAngle, float halfWidth)
        {
            var heading = _east - WorldSide * degrees.Deg();
            return SimPosition.AnnularSector(Center, 19.85f - halfWidth, heading, halfWidth, halfAngle.Deg());
        }

        // Of a green pair, the one on the safe side plants and the other one comes over to the beetle.
        private int GreenOnSafeSide(int pair) => FistSide(pair) == WorldSide ? _order[pair] : _order[pair + 1];
        private int GreenFromUnsafeSide(int pair) => FistSide(pair) == WorldSide ? _order[pair + 1] : _order[pair];

        private int FirstNearBait => GreenFromUnsafeSide(4);
        private int SecondNearBait => GreenOnSafeSide(4);
        private int FirstDistantBait => GreenFromUnsafeSide(6);
        private int SecondDistantBait => GreenOnSafeSide(6);

        private void SpreadForWorld()
        {
            foreach (var slot in _order.Take(4))
                Move(slot, WorldSpot(slot), (45.5, 50.5), ReturnAt);
            // Straight there. A detour could bring the pair within 9 yalms and break the tether.
            Move(FirstDistantBait, WorldSpot(FirstDistantBait), 50.5, ApproachAt, urgent: true);
            Move(SecondDistantBait, WorldSpot(SecondDistantBait), 50.5, ApproachAt, urgent: true);
        }

        private void JoinGreen()
        {
            Move(FirstNearBait, WorldSpot(FirstNearBait), (49.3, 50.8), ReturnAt);
            Move(SecondNearBait, WorldSpot(SecondNearBait), (49.3, 50.8), ReturnAt);
        }

        /// <summary>
        /// Distant World at the safe cardinal wall, Near World between it and the middle, the two blues without a debuff
        /// at the wall away from the beetle. Near World jumps along the inner greens, Distant World to the two outer greens.
        /// </summary>
        private SimPosition WorldSpot(int slot)
        {
            var side = WorldSide;
            if (slot == DistantHolder)
                return WorldEdge(90, 5.5, 0.475f);
            if (slot == NearHolder)
                return Spot(0, 6.4 * side, 0.6f);
            if (slot == FirstDistantBait)
                return Spot(-18.95, 1.31 * side, 0.7f);
            if (slot == SecondDistantBait)
                return Spot(15.75, 10.62 * side, 0.7f);
            if (slot == FirstNearBait)
                return Spot(-9.6, 4.5 * side, 0.4f);
            if (slot == SecondNearBait)
                return Spot(-10.7, 11.2 * side, 0.6f);
            return WorldEdge(54, 4.5, 1);
        }

        /// <summary>The two wait 11 yalms apart, still more than the 9 yalms that break the tether.</summary>
        private void ApproachRing()
        {
            var east = _east - WorldSide * 15.Deg();
            // With 10 degrees off on both sides they are still 10 × cos(10°) ≈ 9.85 yalms apart.
            Move(FirstDistantBait, SimPosition.AnnularSector(Center, 5.5f, east + π, 0.5f, 10.Deg()), 57.5, BreakAt, urgent: true);
            Move(SecondDistantBait, SimPosition.AnnularSector(Center, 5.5f, east, 0.5f, 10.Deg()), 57.5, BreakAt, urgent: true);
        }

        private void ReturnToCenter()
        {
            var area = SimPosition.Ellipse(Center, 4.1f);
            foreach (var slot in _order.Take(6))
                Move(slot, area, (60.7, 63.1), 64);
        }

        /// <summary>Inside the circle they are at most 8.2 yalms apart, before the tether runs out at 62.05.</summary>
        private void BreakGreen()
        {
            var area = SimPosition.Ellipse(Center, 4.1f);
            Move(_order[6], area, 61.5, 64, urgent: true);
            Move(_order[7], area, 61.5, 64, urgent: true);
        }
    }
}
