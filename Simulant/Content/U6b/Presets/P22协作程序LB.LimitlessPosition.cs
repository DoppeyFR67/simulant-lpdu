using Simulant.Simulation.Geometry;
using System;
using System.Linq;
using System.Numerics;
using static Simulant.Content.U6b.Scene;
using static Simulant.Utils.Maths;

namespace Simulant.Content.U6b.Presets
{
    internal sealed partial class P22协作程序LB
    {
        // LPDU: everybody stacks south of the middle Omega-M at max melee (hitbox 5 yalms) and baits the arrow there.
        private static readonly SimPosition ArrowBait = SimPosition.Ellipse(Center + new Vector2(0, 7.5f), 1);
        private readonly Vector2[] _bladeSpots = new Vector2[2];
        private float _arrowHeading;
        private double _shieldDirection;

        /// <summary>一名坦克可能暂时持有双线。另一名坦克随连线转动调整接线点，直到接到自己的线。</summary>
        private void CollectBlades()
        {
            for (var tank = 0; tank < 2; tank++)
            {
                if (tank == Self)
                    continue;

                var actor = Scene.Party[tank];
                var line = _blades[tank];
                actor.FollowForMechanic(Intercept, TimelineOrigin + 14.15);

                SimPosition Intercept()
                {
                    // 接线后改用集合圆心作参考，避免跟随自己的位置不断向分身靠近。
                    var target = line.Target == actor ? ArrowBait.Pos : line.Target.JudgementPosition;
                    return SimPosition.Ellipse(Vector2.Lerp(line.Source.JudgementPosition, target, 0.44f), 0.5f);
                }
            }
        }

        // Seen from a clone 22 yalms out, the wall spot 30.27 degrees further around turns its cone away from the middle the most.
        // Tried in this order: up to 9 degrees closer to the clone, or up to 36 degrees further away from it.
        private static readonly int[] BladeOffsets = { 0, 3, -3, 6, -6, 9, -9, -12, -15, -18, -21, -24, -27, -30, -33, -36 };

        /// <summary>Distance to the middle line of the arrow, which is 10 yalms wide.</summary>
        private float FromArrow(Vector2 position)
            => Math.Abs(Vector2.Dot(position - _archerM.JudgementPosition, Polar(1, _arrowHeading + π / 2)));

        /// <summary>LPDU: both tanks take their tether clockwise along the wall, so the two cones leave a lane through the middle.</summary>
        private void MoveBlades()
        {
            for (var tank = 0; tank < 2; tank++)
            {
                var clone = Center.HeadingTo(_blades[tank].Source.JudgementPosition);
                _bladeSpots[tank] = BladeOffsets.Select(offset => Center + Polar(19, clone - (30.27 - offset).Deg()))
                    .OrderByDescending(spot => Math.Min(6.1f, FromArrow(spot))).First();
                Move(tank, SimPosition.Ellipse(_bladeSpots[tank], 0.8f), 18.05, 18.85, urgent: true);
            }
        }

        /// <summary>
        /// How far a spot is outside of a tank's 90 degree cone. Negative inside.
        /// The tank ends up to 0.8 yalms off its spot, about 11 yalms from the clone, which turns the far end of the cone by more than 2 yalms.
        /// </summary>
        private double FromCone(Vector2 position, int tank)
        {
            var clone = _blades[tank].Source.JudgementPosition;
            var turn = Math.Asin(Math.Min(1, 0.8 / Distance(clone, _bladeSpots[tank])));
            var angle = AngleBetween(clone.HeadingTo(position), clone.HeadingTo(_bladeSpots[tank])) - π / 4 - turn;
            return Distance(clone, position) * Math.Sin(Math.Min(angle, π / 2));
        }

        /// <summary>LPDU: step into Omega-M's hitbox. When the arrow runs through the middle, dodge sideways along the hitbox.</summary>
        private void AvoidArrow()
        {
            var spots = Enumerable.Range(0, 18 * 36).Select(i => Center + Polar(i / 36 * 0.5, (i % 36 * 10).Deg()));
            // Bots end up within 0.8 yalms of the spot: 5 yalms to the arrow and the edges of the cones, plus that and some room.
            var point = spots.OrderBy(spot => 20 * Math.Max(0, 6.15 - FromArrow(spot))
                + 20 * Math.Max(0, 1.1 - Math.Min(FromCone(spot, 0), FromCone(spot, 1)))
                + Distance(spot, Center) + 0.2 * Distance(spot, ArrowBait.Pos)).First();
            for (var slot = 2; slot < 8; slot++)
                Move(slot, SimPosition.Ellipse(point, 0.8f), 17.85, 18.85, urgent: true);
        }

        /// <summary>LPDU: looking at the shield clone, T1 baits front left and T2 front right. Everyone else, flares too, stacks in the middle.</summary>
        private void BaitShield()
        {
            _shieldDirection = Center.HeadingTo(_shieldM.JudgementPosition);
            Move(0, SimPosition.Ellipse(Center + Polar(8, _shieldDirection + π / 6), 1), (23.4, 28.4), 29.6);
            Move(1, SimPosition.Ellipse(Center + Polar(8, _shieldDirection - π / 6), 1), (23.4, 28.4), 29.6);
            for (var slot = 2; slot < 8; slot++)
                Move(slot, SimPosition.Ellipse(Center, 1), (23.4, 28.4), 33.05);
        }

        private void MoveForEnergyStack(int bashed)
        {
            // 被盾击者沿原侧远离分身和人群。另一名坦克须赶在能量投射前回到场中。
            var side = bashed == 0 ? 1 : -1;
            var away = Center + Polar(12, _shieldDirection + side * 115.Deg());
            for (var tank = 0; tank < 2; tank++)
                Move(tank, SimPosition.Ellipse(tank == bashed ? away : Center, 1), 32.2, 33.05, urgent: true);
        }
    }
}
