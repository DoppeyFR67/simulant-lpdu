using Simulant.Content.U6b.ActionDefs;
using Simulant.Content.U6b.Mechanics;
using Simulant.Content.U6b.StatusDefs;
using Simulant.Simulation;
using Simulant.Simulation.Checks;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Linq;
using System.Numerics;
using static Simulant.Content.U6b.Scene;
using static Simulant.Utils.Maths;
using Monitor = Simulant.Content.U6b.Presets.P32屏幕探测.Monitor;

namespace Simulant.Content.U6b.Presets
{
    internal sealed partial class P53三运
    {
        private readonly (int Far, int Near)[] _holders = new (int, int)[2];
        private readonly int[][] _worldGroups = new int[2][];
        private SimTether[] _lines;

        /// <summary>单练模拟前两传的十二层潜能量，连续练习保留队员实有层数。</summary>
        protected override void SeedEnergy()
        {
            var order = Random.Shuffled(AllSlots);
            for (var i = 0; i < 8; i++)
                SetEnergy(order[i], i < 4 ? 2 : 1);
        }

        private void AddWorlds(SimTimeline timeline)
        {
            timeline.At(26.8, () => AssignWorld(0), "Omega markers 1");
            timeline.At(30.55, StartMonitor, "Oversampled Wave Cannon cast and spots");
            timeline.At(40, () => ClearNumbers(0), "First in Line ends");
            timeline.At(40.1, () => ResolveJumps(0), "Near / Distant World 1");
            timeline.At(40.1, () => _beetle.PlayTimeline(7747), "Omega clone appears");
            timeline.At(40.8, () => ClearGroup(BaitMarkers), "Clear Omega markers 1");
            timeline.At(42.7, () => AssignWorld(1), "Omega markers 2");
            timeline.At(AutoMark ? 42.7 : 43.6, StartFourthWorld, "Tethers and spots by marker");
            timeline.At(43.65, () => _body.PlayTimeline(7737), "Omega leaves");
            timeline.At(44.15, ConnectLines, "Blaster tethers");
            timeline.At(44.25, () => _beetle.Cast(Actions.冲击波_四传读条), "Blaster cast");
            timeline.At(46.05, () => _body.Despawn(), "Remove the Omega body");
            timeline.At(56.4, ResolveLines, "Blasters");
            timeline.At(58, () => ClearNumbers(1), "Second in Line ends");
            timeline.At(58.1, () => ResolveJumps(1), "Near / Distant World 2");
            timeline.At(59.5, () => _beetle.PlayTimeline(7737), "Omega clone leaves");
            timeline.At(60.7, () => ClearGroup(BaitMarkers), "Clear Omega markers 2");
            timeline.At(61.7, () => _beetle.Despawn(), "Remove the Omega clone");
        }

        /// <summary>一次抽出四名不同的世界持有者，一号在三传结算，二号在四传结算。</summary>
        private void MarkWorlds()
        {
            var pool = new[] { World.Far1, World.Near1, World.Far2, World.Near2, World.None, World.None, World.None, World.None };
            var draws = SelfWorld == World.Random
                ? AssignmentRandom.EqualDraw(pool, Random)
                : AssignmentRandom.EqualDraw(pool, Random, Self, world => world == SelfWorld);

            for (var i = 0; i < 2; i++)
            {
                var far = Array.IndexOf(draws, i == 0 ? World.Far1 : World.Far2);
                var near = Array.IndexOf(draws, i == 0 ? World.Near1 : World.Near2);
                _holders[i] = (far, near);
                远近世界.Mark(this, near, far, i == 0 ? 32 : 50);
                Scene.Party[near].SetStatus(Statuses.目标序号[i]);
                Scene.Party[far].SetStatus(Statuses.目标序号[i]);
            }
        }

        private void ClearNumbers(int round)
        {
            var holders = _holders[round];
            Scene.Party[holders.Far].RemoveStatus(Statuses.目标序号[round]);
            Scene.Party[holders.Near].RemoveStatus(Statuses.目标序号[round]);
        }

        /// <summary>三传给二号世界持有者预留一层，优先让预计满层者引导屏幕。四传按实际层数选接线人。</summary>
        private void AssignWorld(int round)
        {
            var marks = new[] { _holders[round].Far, _holders[round].Near };
            var rest = AllSlots.Except(marks)
                .OrderByDescending(slot => Energy(slot) + (round == 0 && (_holders[1].Far == slot || _holders[1].Near == slot) ? 1 : 0) >= 3)
                .ThenByDescending(slot => round == 0 && Energy(slot) == 2)
                .ThenBy(slot => slot)
                .ToArray();

            // Within the Binds and within the Attacks it goes by party order.
            Array.Sort(rest, 0, 2);
            Array.Sort(rest, 2, 4);
            _worldGroups[round] = marks.Concat(rest).ToArray();
            // LPDU does not mark the two worlds, they see their own debuff.
            MarkGroup(BaitMarkers, _worldGroups[round].Skip(2).ToArray());
        }

        private void ReadGroup(int round)
        {
            var marks = ReadBaiters();
            var holders = _worldGroups[round].Take(2).ToArray();
            if (marks != null && !marks.Intersect(holders).Any())
                _worldGroups[round] = holders.Concat(marks).ToArray();
        }

        private void ResolveJumps(int round)
        {
            // Near World jumps to Attack 2 and 3, Distant World to Attack 1 and 4.
            var group = _worldGroups[round];
            远近世界.Resolve(this, _holders[round].Near, _holders[round].Far, group[5], group[6], group[4], group[7]);
        }

        private void StartMonitor()
        {
            var right = BossMonitor == Monitor.Right;
            ReadGroup(0);
            var group = _worldGroups[0];
            var action = right ? Actions.探测式波动炮_P5右 : Actions.探测式波动炮_P5左;
            var expected = new[] { group[2], group[3] };
            _body.Cast(action, heading: πf)
                .OnHit(hit => 探测式波动炮.Scan(this, _body, hit.Center, hit.Heading, right, expected));
            for (var i = 0; i < 8; i++)
                Move(group[i], ScreenSpot(i, right ? 1 : -1), (34.3, 38.8), 42.7);
        }

        /// <summary>
        /// First worlds, true north. Both Binds stand on the side of the screen at the intercardinal markers. On the safe side,
        /// Attack 1 to 4 line up along the wall from north to south, Distant World is south and Near World east or west, one ring in.
        /// </summary>
        /// <param name="screen">1 when the screen hits east, -1 for west.</param>
        private static SimPosition ScreenSpot(int index, int screen)
        {
            switch (index)
            {
                case 0: return Spot(-1, 9.6f, 0.4f);
                // A step north of the marker, so the first jump goes to Attack 2 and not back from there.
                case 1: return Spot(-10.3f, -0.9f, 0.3f);
                case 2: return Spot(10.3f, -10.3f, 0.8f);
                case 3: return Spot(10.3f, 10.3f, 0.8f);
                case 4: return Spot(-1.5f, -19.2f, 0.4f);
                case 5: return Spot(-18.9f, -3.4f, 0.3f);
                case 6: return Spot(-18.8f, 3.9f, 0.3f);
                default: return Spot(-1.5f, 19.2f, 0.4f);
            }

            SimPosition Spot(float x, float y, float tolerance)
                => SimPosition.Ellipse(Center + new Vector2(x * screen, y), tolerance);
        }

        /// <summary>
        /// Second worlds, the beetle is north. Both Binds pull their tether to the wall behind the north intercardinal markers.
        /// Near World is south and Distant World east, one ring in. Attack 1 to 4 go along the wall from east over south to west.
        /// </summary>
        private static SimPosition TetherSpot(int index, int beetleDir4)
        {
            switch (index)
            {
                case 0: return Spot(10.2f, 0, 0.4f);
                case 1: return Spot(0, 9.9f, 0.4f);
                case 2:
                case 3:
                    // The two Blasters reach 15 yalms, also to Distant World.
                    var side = index == 2 ? -1 : 1;
                    return SimPosition.AnnularSector(Center, 19.1f, StepToRad(beetleDir4, 4) + (side * 150.5).Deg(), 0.5f, 2.Deg());
                case 4: return Spot(19.45f, 0, 0.35f);
                case 5: return Spot(4, 18.9f, 0.3f);
                case 6: return Spot(-4, 18.9f, 0.3f);
                default: return Spot(-19.45f, 0, 0.35f);
            }

            SimPosition Spot(float x, float y, float tolerance)
                => SimPosition.Ellipse(Center + new Vector2(x, y).RotateDir(beetleDir4, 4), tolerance);
        }

        private void StartFourthWorld()
        {
            ReadGroup(1);
            var group = _worldGroups[1];
            var anchor = _beetle.Pos;
            var inward = anchor.HeadingTo(Center);
            for (var i = 0; i < 8; i++)
            {
                if (i == 2 || i == 3)
                {
                    // 发线前先分左右靠近分身，避免两人挤在同一个接线点。
                    var angle = inward + (i == 2 ? -25 : 25).Deg();
                    Move(group[i], SimPosition.AnnularSector(anchor, 10, angle, 0.6f, 4.Deg()), 44.15, 44.15, urgent: true);
                }
                else
                    MoveViaInside(group[i], TetherSpot(i, _beetleDir4), (46.8, 50.5), 60.5);
            }
        }

        /// <summary>先随机连两名不同队员，Bind 1、2 须实际接线。两根线在结算前都能再次转移。</summary>
        private void ConnectLines()
        {
            _lines = Random.Shuffled(AllSlots).Take(2)
                .Select(slot => Scene.Party[slot].TetherTo(_beetle, 89).AllowPickup(TetherEnd.Source))
                .ToArray();
            FollowLine(2);
            FollowLine(3);
        }

        /// <summary>Bind 1 接左线，Bind 2 接右线。拿到任意一根就直接拉开，线被接走时重新找空线。</summary>
        private void FollowLine(int index)
        {
            var group = _worldGroups[1];
            if (group[index] == Self)
                return;

            var actor = Scene.Party[group[index]];
            var partner = Scene.Party[group[index ^ 1]];
            var left = index == 2;
            var anchor = _beetle.Pos;
            var inward = anchor.HeadingTo(Center);
            var destination = TetherSpot(index, _beetleDir4);
            actor.FollowForMechanic(Target, TimelineOrigin + 60.5);

            SimPosition Target()
            {
                var a = _lines[0].Source;
                var b = _lines[1].Source;
                if (a == actor || b == actor)
                    return destination;

                var first = inward.RelAngleTo(anchor.HeadingTo(a.Pos));
                var second = inward.RelAngleTo(anchor.HeadingTo(b.Pos));
                double angle;
                if (a == partner)
                    angle = second;
                else if (b == partner)
                    angle = first;
                else
                    angle = left ? Math.Min(first, second) : Math.Max(first, second);

                // 各向外侧偏 1～4 度，横向偏移不超过 0.74 米。短线贴边时限制方向，
                // 距分身 10.6 米、偏离场中方向 73.5 度的最外角仍在电网内。
                var turn = angle + (left ? -2.5 : 2.5).Deg();
                turn = Math.Max(-72.Deg(), Math.Min(72.Deg(), turn));
                return SimPosition.AnnularSector(anchor, 10, inward + turn, 0.6f, 1.5.Deg());
            }
        }

        private void ResolveLines()
        {
            var holders = _lines.Select(line => Scene.Party.IndexOf(line.Source)).ToArray();
            foreach (var line in _lines)
                line.Cancel();

            _beetle.Execute(Actions.冲击波_四传);
            foreach (var holder in holders)
                Blast(holder);

            // 即使漏接也先按实际持线人放两次冲击波。
            var error = MechanicError.Fixed("Blaster (Bind 1 and 2 take the tethers)", _worldGroups[1].Skip(2).Take(2), holders);
            if (error.Missing.Count != 0)
                Fail(error);
        }

        private void Blast(int holder)
        {
            var name = $"Blaster ({Roles[holder]} has the tether)";
            var action = Actions.冲击波_四传连线;
            Scene.Run(new AreaCheck(name, action, centerSlot: holder)
            {
                Visual = ApplyBlast
            }.RequireSlots(holder).ReportTo(this, holder));

            void ApplyBlast(CheckResult result)
            {
                var helper = Scene.NextDummy(_beetle.Pos, _beetle.Heading);
                var hit = helper.Execute(action, Scene.Party[holder], _beetle.Heading, result: result);
                foreach (var actor in hit.HitActors)
                {
                    ApplyDoom(actor, helper, 11);
                    actor.RefreshStatus(Statuses.体力衰减.Duration(3), source: helper);
                }
            }
        }
    }
}
