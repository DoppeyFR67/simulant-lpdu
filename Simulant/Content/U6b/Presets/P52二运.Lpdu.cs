using Simulant.Game.FFCS.Client.Game.UI;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Timeline;
using System;
using System.Linq;
using System.Numerics;
using static Simulant.Content.U6b.Scene;
using static Simulant.Utils.Maths;

namespace Simulant.Content.U6b.Presets
{
    /// <summary>
    /// LPDU "Waymark Towers": line up by symbol in front of Omega-M, spread to the waymarks, remember yours for the tower,
    /// then three players north at Omega-F and five south for the arms and the worlds.
    /// </summary>
    internal sealed partial class P52二运
    {
        // LPDU marks the two worlds as well, the other six are the same marks as in Omega.
        private static readonly MarkerType[] LpduWorldMarks = { MarkerType.Cross, MarkerType.Triangle };

        // Symbols come in the order circle, triangle, square, cross. In front of Omega-M: cross, square, circle, triangle.
        private static readonly int[] SymbolRow = { 2, 3, 1, 0 };

        // Towers by waymark A 4 D 3 C 2 B 1, in 1/16 turns counterclockwise from the north of the tower pattern.
        private static readonly int[] FarTowerOfWaymark = { 4, 10, 12, 6, 10, 0, 6, 0 };
        private static readonly int[] MidTowerOfWaymark = { 5, 11, 11, 5, 9, 15, 7, 1 };

        private readonly int[] _row = new int[8];

        /// <summary>
        /// Counted from Omega-M, the first pair with one marker takes north west (no marker) and south east (marker),
        /// the second one north east and south west. The first pair with two markers takes north and south, the second one west and east.
        /// The symbols are dealt to fit that, so the number chosen in the options stays.
        /// </summary>
        private void DrawSymbols()
        {
            PutFirst(0, 1);
            PutFirst(3, 2);
            for (var symbol = 0; symbol < 4; symbol++)
            {
                var pair = _lineSources[symbol] / 2;
                _row[_pairs[2 * pair]] = _row[_pairs[2 * pair + 1]] = SymbolRow[symbol];
            }
            _spread = _pairs.Take(4).Concat(LeftFirst(2)).Concat(LeftFirst(3)).ToArray();

            void PutFirst(int pair, int other)
            {
                var a = Array.FindIndex(_lineSources, source => source / 2 == pair);
                var b = Array.FindIndex(_lineSources, source => source / 2 == other);
                if (SymbolRow[a] > SymbolRow[b])
                    (_lineSources[a], _lineSources[b]) = (_lineSources[b], _lineSources[a]);
            }

            int[] LeftFirst(int pair) => new[] { _pairs[2 * pair], _pairs[2 * pair + 1] }.OrderBy(slot => Priority[slot]).ToArray();
        }

        private bool IsLeft(int slot) => Priority[slot] < Priority[_pairs[Array.IndexOf(_pairs, slot) ^ 1]];

        private void BuildLineup(SimTimeline timeline)
        {
            timeline.At(5.2, () => MoveAll(ColumnSpot, 7.9, 9.5, urgent: true), "Line up in two columns");
            timeline.At(10.3, () => MoveAll(SymbolSpot, (12.5, 15.5), 18.2), "Line up by symbol in front of Omega-M");
        }

        /// <summary>
        /// Two columns before the symbols come, left the first four of the order and right the last four. The outer ends of the order stand in front.
        /// When a pair is in one column, the one further back crosses over, which is what IsLeft says.
        /// </summary>
        private SimPosition ColumnSpot(int slot)
        {
            var place = AllSlots.Count(other => Priority[other] < Priority[slot]);
            var left = place < 4;
            return SimPosition.Ellipse(Center + new Vector2(left ? -3.6f : 3.6f, -6.5f + 3.4f * (left ? place : 7 - place)), 0.4f);
        }

        /// <summary>Two columns in front of Omega-M, the partner beside you.</summary>
        private SimPosition SymbolSpot(int slot)
            => MaleSpot(IsLeft(slot) ? -3 : 3, -18.2f + 2.3f * _row[slot], 0.4f);

        private SimPosition MaleSpot(float x, float y, float tolerance)
            => SimPosition.Ellipse(Center + new Vector2(x, y).RotateDir(_maleDir8, 8), tolerance);

        /// <summary>
        /// The waymark you stood on decides the tower, whatever way the pattern is turned. A to D go south, 1 and 2 north,
        /// 3 and 4 south for far and to the sides for mid.
        /// </summary>
        private int LpduTowerDir16(int index, int patternDir16)
        {
            var waymark = DiagonalDir16(index) / 2;
            // The mid pattern is written down from its other end.
            return Mod((Far ? FarTowerOfWaymark[waymark] : MidTowerOfWaymark[waymark] + 7) + patternDir16, 16);
        }

        /// <summary>Everybody who goes north needs a stack of Dynamis. The two arms go to the first two of them.</summary>
        private void AssignLpduWorld()
        {
            var free = AllSlots.Where(slot => slot != _farWorld && slot != _nearWorld).ToArray();
            var north = free.OrderByDescending(slot => Energy(slot) > 0).ThenBy(slot => slot).Take(3).ToArray();
            _world = new[] { _farWorld, _nearWorld }.Concat(north).Concat(free.Except(north)).ToArray();
            MarkGroup(LpduWorldMarks.Concat(BaitMarkers).ToArray(), _world);
        }

        // Who has the worlds is known from the debuffs.
        private int[] ReadLpduWorld()
        {
            var marks = ReadBaiters();
            return marks == null || marks.Contains(_farWorld) || marks.Contains(_nearWorld)
                ? null : new[] { _farWorld, _nearWorld }.Concat(marks).ToArray();
        }

        // All spots of the second half are for a counterclockwise laser and mirrored for a clockwise one.
        private int Mirror => Clockwise ? -1 : 1;

        /// <summary>
        /// Attack 1 and both Binds beside Omega-F, the rest on the opposite side, all behind the laser as it starts to turn.
        /// At the wall in that order Bind 1, Attack 1, Bind 2 and Attack 2, 3, 4. Near World waits closer to the laser than Distant World.
        /// </summary>
        private SimPosition LpduWaitingPosition(int index)
        {
            switch (index)
            {
                case 0: return Wait(15.6f, 41.5);
                case 1: return Wait(15, 32);
                // The cross of Omega-F reaches up to 5 yalms from her, so the three stay close to the wall.
                case 2: return Wait(19.1f, 180 + 22.5);
                case 3: return Wait(19.1f, 180 + 32);
                case 4: return Wait(19.1f, 180 + 27.3);
                case 5: return Wait(19.1f, 22.5);
                case 6: return Wait(19.1f, 28);
                default: return Wait(19.1f, 33.5);
            }

            // Degrees clockwise from south.
            SimPosition Wait(float radius, double degrees)
                => SimPosition.AnnularSector(Center, radius, (-Mirror * degrees).Deg().ToWorldHeading(FemaleNorth), 0.4f, 1.1.Deg());
        }

        /// <summary>
        /// Bind 1 follows the laser around, Bind 2 and Near World stop short until it ends. Near World and its two baiters go to the side it turns to,
        /// Distant World and Attack 4 stay south, Attack 1 plants north.
        /// </summary>
        private void FollowLaserLpdu()
        {
            for (var index = 0; index < 8; index++)
            {
                var spot = index == 1 ? Relative(7.6f * Mirror, 6.8f, 0.4f)
                    : index == 3 ? SimPosition.AnnularSector(Center, 19.1f, (Mirror * 147).Deg().ToWorldHeading(FemaleNorth), 0.4f, 1.Deg())
                    : LpduWorldPosition(index);
                Move(_world[index], spot, 63.65, 66.4, urgent: true);
            }
        }

        private void FinishRotationLpdu()
        {
            foreach (var index in new[] { 1, 3 })
                Move(_world[index], LpduWorldPosition(index), 63.65, 66.4, urgent: true);
        }

        /// <summary>
        /// Distant World is one ring in front of the south marker and jumps north, then south. Near World is one ring in front of the marker
        /// at the side and jumps to Attack 2, then 3. The two Binds at the wall behind the north intercardinal markers bait the arms.
        /// </summary>
        private SimPosition LpduWorldPosition(int index)
        {
            switch (index)
            {
                case 0: return Relative(0, 9.7f, 0.5f);
                case 1: return Relative(10.2f * Mirror, 0, 0.4f);
                case 2: return Relative(-13.4f * Mirror, -13.4f, 0.5f);
                case 3: return Relative(13.4f * Mirror, -13.4f, 0.5f);
                case 4: return Relative(0, -19.4f, 0.4f);
                case 5: return Relative(19.45f * Mirror, 0, 0.35f);
                case 6: return Relative(18.2f * Mirror, 6.8f, 0.35f);
                default: return Relative(0, 19.4f, 0.4f);
            }
        }
    }
}
