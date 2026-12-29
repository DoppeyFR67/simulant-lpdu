using Simulant.Content.U6b.ActionDefs;
using Simulant.Content.U6b.EntityDefs;
using Simulant.Content.U6b.Mechanics;
using Simulant.Content.U6b.StatusDefs;
using Simulant.Core.Environment;
using Simulant.Simulation;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static Simulant.Content.U6b.Scene;
using static Simulant.Utils.Maths;

namespace Simulant.Content.U6b.Presets
{
    /// <summary>从德尔塔潜能量起读开始，至第一次远近世界后最后一组近线断开。</summary>
    [PhaseSelectionOrder(5.1)]
    internal sealed partial class P51一运 : P5DynamisPresetBase
    {
        internal enum Side
        {
            [RandomEnum(Left, Right)]
            Random,
            Left,
            Right
        }

        public override string Name => "P5-1 Delta";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 12, 29);
        public override string Description =>
            "LPDU: Blues to Beetle. The eye is north, blue tethers go west and green tethers east. Healers take the short or inner pair.\n" +
            "LPDU uses no head markers here, they only show you your spot: Bind = long blues, Ignore = short blues, Attack 1 and 2 = inner greens, Attack 3 and 4 = outer greens. 1 and 3 start north, 2 and 4 south.";
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            Choice(nameof(Monitor), "Boss screen", Side.Random,
                (Side.Random, "Random"), (Side.Left, "Left"), (Side.Right, "Right")),
            Choice(nameof(Sweep), "Swivel Cannon", Side.Random,
                (Side.Random, "Random"), (Side.Left, "Left"), (Side.Right, "Right"))
        };

        internal Side Monitor { get; set; }
        internal Side Sweep { get; set; }
        protected override int Operation => 1;
        protected override double EndAt => 64;
        protected override int HelperCount => 12;

        // 发线顺序为近世界组、远世界组、两组绿线。每对先发起端、后接收端，合拳沿用这个顺序。
        private int[] _lineSlots;
        // Spots: long blues, short blues, inner greens, outer greens. The first of each pair starts north.
        private int[] _order;
        private uint _eyeSlot;
        private double _east;
        private SimActor _head;
        private SimActor _eye;
        private SimActor _clone;
        private int _screen;
        private bool _screenRight;
        private int _shield;

        protected override void LoadSubPresetOptions(PresetConfiguration options)
        {
            Monitor = Side.Random.ResolveRandom(Random);
            Sweep = Side.Random.ResolveRandom(Random);
        }

        internal override SimTimeline BuildMechanic()
        {
            var timeline = base.BuildMechanic();
            DrawGroups();
            timeline.At(0.25, SpawnClones, "Spawn both side Omegas");
            timeline.At(8.05, StartDelta, "Eye, Near / Distant World and four tethers");
            timeline.At(15.3, () => _clone.Execute(Actions.生成外设), "Peripheral Synthesis");
            timeline.At(16.2, SpawnFists, "Hidden fists spawn under everyone");
            timeline.At(18.35, () => _head.Execute(Actions.手臂归档), "Archive Peripheral");
            timeline.At(21.35, SpawnArms, "Six arms appear");
            timeline.At(23.4, MarkTurns, "Arm rotation markers");
            timeline.At(24.05, () => Scene.PlayMapEffect(_eyeSlot, 0x80), "Optical Laser tell");
            timeline.At(26.3, ShowShield, "Omega-M with shield to the middle");
            timeline.At(26.8, () => Scene.PlayMapEffect(_eyeSlot, 0x1000, 1), "Optical Laser fires");
            timeline.At(26.9, () => 光学射线F.Cast(this, _eye), "Optical Laser");
            timeline.At(28.25, LockFists, "Fists lock on and get their colour");
            timeline.At(28.5, StartMonitor, "Delta monitor and Oversampled Wave Cannon");
            timeline.At(28.5, () => OmegaMF.ShieldCombo(this, Scene.OmegaM, _order.Take(4), ShieldBash), "Beyond Defense cast");
            timeline.At(33.25, HideFists, "Remove the fists");
            timeline.At(33.7, AimArms, "Arms aim at the closest player");
            timeline.At(39.7, HideArms, "Arms leave");
            BuildSweep(timeline);
            timeline.At(41.6, HideHead, "Omega leaves");
            timeline.At(41.75, () => Scene.PlayMapEffect(_eyeSlot, 8), "Eye vanishes");
            timeline.At(41.8, () => Scene.OmegaM.PlayTimeline(7737), "Omega-M leaves");
            timeline.At(51.95, ReturnMale, "Omega-M returns");
            timeline.At(52.15, FirstWorld, "First Near / Distant World");
            timeline.At(54.6, HideClone, "Omega clone leaves");
            timeline.At(55.1, ClearEnergyGroup, "Clear Delta markers");
            timeline.At(56.15, RestoreMale, "Omega-M targetable again");
            BuildMovement(timeline);
            return timeline;
        }

        private void DrawGroups()
        {
            var eyeDir4 = Random.Next(4);
            _eyeSlot = (uint)(1 + 2 * eyeDir4);
            _east = π / 2 - eyeDir4 * π / 2;
            _lineSlots = Random.Shuffled(AllSlots);
            _order = SortPairs();
            _screen = _order[Random.Next(4)];
            _screenRight = Random.Next(2) == 0;
            DrawFistColors();
        }

        /// <summary>
        /// Healers take the short blue and the inner green pair. If that does not decide it, Distant World is in the long pair,
        /// as in the example of the LPDU plan. Who of a pair starts north is random.
        /// </summary>
        private int[] SortPairs()
        {
            var longBlue = Healers(2) > Healers(0) ? 0 : 2;
            var innerGreen = Healers(6) > Healers(4) ? 6 : 4;
            return new[] { longBlue, longBlue ^ 2, innerGreen, innerGreen ^ 2 }.SelectMany(NorthFirst).ToArray();

            int Healers(int pair) => _lineSlots.Skip(pair).Take(2).Count(slot => slot == 2 || slot == 3);

            int[] NorthFirst(int pair)
            {
                var north = Random.Next(2);
                return new[] { _lineSlots[pair + north], _lineSlots[pair + 1 - north] };
            }
        }

        private Vector2 Point(double x, double y) => Center + Polar(x, _east) + Polar(y, _east - π / 2);

        private void SpawnClones()
        {
            var eye = Npcs.光学单元.At(Point(0, -45), (float)NormalizeRad(_east - π / 2));
            Scene.EntityManager.SpawnNetworkBNpc(eye, actor => _eye = actor);
            var clone = Npcs.欧米茄分身.At(Point(-20, 0), (float)_east);
            clone.AnimationState = 16;
            Scene.EntityManager.SpawnNetworkBNpc(clone, actor => _clone = actor);
            var head = Npcs.欧米茄本体.At(Point(20, 0), (float)NormalizeRad(_east + π));
            Scene.EntityManager.SpawnNetworkBNpc(head, actor => _head = actor);
        }

        private void StartDelta()
        {
            for (var i = 0; i < 8; i += 2)
                AssignTether(i);
            Scene.OmegaM.SetTargetable(false);
            Scene.OmegaM.PlayTimeline(7737);
            _head.PlayTimeline(7747);
            _clone.PlayTimeline(7747);
            Scene.PlayMapEffect(_eyeSlot, 2);
            MarkEnergyGroup(_order);
        }

        private void ShowShield()
        {
            Scene.OmegaM.ActorSetPos(new Vector3(Center, 0), 0);
            OmegaMF.DrawWeapon(Scene.OmegaM);
            Scene.OmegaM.PlayTimeline(7747);
        }

        /// <summary>两块屏幕分别读取持有者的判定位置与面向，绿线两组各出一人引导每块屏幕。</summary>
        private void StartMonitor()
        {
            var holder = Scene.Party[_screen];
            var status = _screenRight ? Statuses.探测式波动炮_右 : Statuses.探测式波动炮_左;
            holder.SetStatus(status);
            var right = Monitor == Side.Right;
            var action = right ? Actions.探测式波动炮_P5右 : Actions.探测式波动炮_P5左;
            _head.Cast(action, heading: (float)NormalizeRad(_east + π)).OnHit(Scan);

            void Scan(ActionResult hit)
            {
                var (bossTargets, playerTargets) = MonitorTargets();
                探测式波动炮.Scan(this, _head, hit.Center, hit.Heading, right, bossTargets);
                探测式波动炮.Scan(this, holder, holder.JudgementPosition, holder.JudgementHeading, _screenRight, playerTargets);
                holder.RemoveStatus(status);
            }
        }

        private void HideHead()
        {
            _head.PlayTimeline(7737);
            _head.Despawn(2.2);
            _eye.Despawn();
        }

        private void ReturnMale()
        {
            Scene.OmegaM.ActorSetPos(new Vector3(Center, 0), πf);
            Scene.OmegaM.SetModelAttributes(50);
            Scene.OmegaM.SetModelState(0);
            Scene.OmegaM.PlayTimeline(7747);
        }

        private void FirstWorld()
            => 远近世界.Resolve(this, NearHolder, DistantHolder, FirstNearBait, SecondNearBait, FirstDistantBait, SecondDistantBait);

        private void HideClone()
        {
            _clone.PlayTimeline(7737);
            _clone.Despawn(2.35);
        }

        private void RestoreMale()
        {
            Scene.OmegaM.SetTargetable(true);
            Scene.OmegaM.FollowTopEnmity = EnmityFollowMode.FacingOnly;
        }

        /// <summary>四对线同时预告 18 秒。实线激活后，远线有 12 秒拉开，近线有 36 秒靠近。</summary>
        private void AssignTether(int index)
        {
            var near = index >= 4;
            var smell = near ? Statuses.代码异味_近P5 : Statuses.代码异味_远P5;
            var regression = near ? Statuses.回归方程_近P5 : Statuses.回归方程_远P5;
            var first = Scene.Party[_lineSlots[index]];
            var second = Scene.Party[_lineSlots[index + 1]];
            first.SetStatus(smell);
            second.SetStatus(smell.OnExpire(_ =>
                回归方程.Activate(this, first.GetTether(), regression, near ? "Delta / green tether" : "Delta / blue tether", "Oversampled Wave Cannon or Near / Distant World")));
            first.TetherTo(second, near ? 200u : 201u);
            if (!near)
                first.SetStatus((index == 0 ? Statuses.你好近处世界 : Statuses.你好远处世界).Duration(44));
        }
    }
}
