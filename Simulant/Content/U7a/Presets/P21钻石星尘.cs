using Simulant.Content.U7a.EntityDefs;
using Simulant.Content.U7a.ActionDefs;
using Simulant.Content.U7a.StatusDefs;
using Simulant.Content.U7a.Entities;
using Simulant.Content.U7a.Mechanics;
using Simulant.Core.Environment;
using Simulant.Core;
using Simulant.Game;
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
    [PhaseSelectionOrder(2.1)]
    internal sealed class P21钻石星尘 : U7aPreset
    {
        private readonly IcePuddles _icePuddles = new IcePuddles();

        public override PhaseData Phase => Scene.P2;
        protected override SimActor PrepareBosses()
            => Scene.PrepareIceMaiden(Center, 0, lightForm: false);

        public override string Name => "P2-1 Diamond Dust";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 11, 26);
        public override string Description => "In / out with cones and ice flowers, then knockback, stacks and puddles, look away, slide on the ice and Twin Stillness / Silence.";
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase> 
        { 
            Role8Option()
        };

        private const double SouthernJumpAt = -1.367;

        protected override double OpeningLeadIn => -SouthernJumpAt;

        // 第三批冰柱从读条到结算，冰柱共读条 2 次、结算 8 次，
        // 期间还有 4 次冰石、12 次冰针读条和 12 次冰针结算，以及 2 次罪神圣。
        protected override int HelperCount => 40;

        protected override void PrepareExercise()
            => AssignPositions(Random.Next(2) == 0, Random.Next(2) == 0,
                Random.Next(2) == 0, Random.Next(4), Random.Next(8), Random.Next(8));

        protected override SimPosition InitialPartyPosition(int slot) => OpeningArea(Center, slot);

        protected override void BeforeMainTimeline()
        {
            ScheduleAtOrNow(SouthernJumpAt, () => Scene.ShivaP2.SetModelState(Npcs.希瓦战斗姿态), "Usurper of Frost start form");
            ScheduleAtOrNow(SouthernJumpAt, () => Scene.ShivaP2.ExecuteAt(Actions.跳跃_光, Scene.Ground(SouthernLanding)),
                "Usurper of Frost jumps south");
            ScheduleAtOrNow(-0.567, () => Scene.FinishJump(Scene.ShivaP2, SouthernLanding, 0), "Usurper of Frost lands south");
            ScheduleAtOrNow(-0.455, () => AttackTopEnmity(Actions.AutoAttack_P2), "Usurper of Frost auto-attack");
        }

        private const float MaxTolerance = 2;
        private static readonly int[] Cardinal = { 0, 6, 2, 4, 2, 4, 0, 6 };
        private static readonly (int Start, int Step)[] TrailAngles =
        {
            (160, -32), (135, -25), (90, -20), (45, 25)
        };

        internal bool Axe { get; private set; }
        internal bool FrontFirst { get; private set; }
        internal bool SecondSafeBehind => !FrontFirst;
        internal bool ReflectionOnKnockbackAxis => TrailCase == 0;
        internal int First { get; private set; }
        internal int Reflection { get; private set; }
        internal int Gaze { get; private set; }
        internal int[] Marked { get; private set; }
        internal int[] Unmarked { get; private set; }
        internal int[] IcicleDirections { get; private set; }

        internal void AssignPositions(bool axe, bool frontFirst, bool markersOnDamageDealers, int first, int reflection, int gaze)
        {
            Axe = axe;
            FrontFirst = frontFirst;
            First = first % 4;
            Reflection = reflection;
            Gaze = gaze;
            Marked = Enumerable.Range(markersOnDamageDealers ? 4 : 0, 4).ToArray();
            Unmarked = Enumerable.Range(markersOnDamageDealers ? 0 : 4, 4).ToArray();
            IcicleDirections = new[] { First, First + 4 }.Concat(Enumerable.Range(0, 8).Where(dir => dir % 2 != First % 2))
                .Concat(new[] { (First + 2) % 8, (First + 6) % 8 }).ToArray();
        }

        internal SimPosition OpeningArea(Vector2 center, int slot)
            => SimPosition.Ellipse(center + PolarDir8(4, P2SpreadDir8[slot]), MaxTolerance);

        internal SimPosition KickArea(Vector2 center, int slot)
        {
            var marked = Marked.Contains(slot);
            var radius = Axe ? (marked ? 19.2f : 17f) : marked ? 3.4f : 1.7f;
            var tolerance = Axe ? (marked ? 0.65f : 0.7f) : marked ? 0.5f : 0.65f;
            // 钢铁的站位离场心较远，按扇环角点不超过两米预先限幅。
            var angle = Axe ? (marked ? 5.55 : 6.19) : marked ? 7 : 9;
            return BaitArea(center, slot, marked, radius, tolerance, angle);
        }

        internal SimPosition IceMarkerArea(Vector2 center, int slot)
        {
            if (!Marked.Contains(slot))
                return BaitArea(center, slot, false, Axe ? 4.75f : 1.7f, 0.65f, 9);

            // 远端冰花的双十字需要给两处击退落点留出横向通道。
            return BaitArea(center, slot, true, Axe ? 19.2f : 8.05f, 0.55f, Axe ? 1.55 : 3.1);
        }

        private double KnockbackHeading(int group) => (First + group * 4).Dir8ToRad();

        internal SimPosition KnockbackArea(Vector2 center, int group)
        {
            const float inner = 4;
            // 击退十二米后接近二十米电网，外沿留五厘米用于坐标量化。
            const float outer = 7.95f;
            return SimPosition.AnnularSector(center, (inner + outer) / 2, KnockbackHeading(group), (outer - inner) / 2, 10.Deg());
        }

        internal SimPosition FlowerDodgeArea(Vector2 center, int group)
            => SimPosition.AnnularSector(center, 17.35f, KnockbackHeading(group), 0.38f, 2.8.Deg());

        private int TrailCase => Mod(Reflection - First, 4);

        private int TrailIndex(int group)
        {
            var relative = Mod(Reflection - First - group * 4, 8);
            return relative >= 4 ? 0 : 1;
        }

        private int StackAngle(int route, int wave)
        {
            var angles = TrailAngles[TrailCase];
            return angles.Start + angles.Step * wave - 180 * route;
        }

        internal SimPosition StackArea(Vector2 center, int group, int wave)
        {
            var route = TrailIndex(group);
            var radius = TrailCase == 0 ? 16f : TrailCase == 3 || TrailCase == 2 && route == 1 ? 18.75f : 18f;
            var heading = StackAngle(route, wave).Deg().ToWorldHeading(ReflectionHeading);
            return SimPosition.AnnularSector(center, radius, heading, radius == 18.75f ? 1.15f : 1.2f, 3.3.Deg());
        }

        internal bool StartsBehind(int group) => Math.Abs(StackAngle(TrailIndex(group), 3)) < 90;

        internal bool IsBehind(Vector2 center, Vector2 position) => Vector2.Dot(position - center, PolarDir8(1, Reflection)) > 0;

        private Vector2 IceOffset(float slot, bool behind)
        {
            var side = behind ? 1 : -1;
            // 同轴时两侧落点横向让开冰圈，给正式滑冰留出穿场通道。
            var aligned = ReflectionOnKnockbackAxis;
            var shift = aligned ? 4.1f * side : 0;
            var distance = aligned ? 15.95f : 16.15f;
            return PolarDir8(distance * side, Reflection) + PolarDir8((slot - 3.5f) * 0.14f + shift, Reflection + 2);
        }

        internal SimPosition IceArea(Vector2 center, int slot, bool behind)
            => SimPosition.Ellipse(center + IceOffset(slot, behind), 1.04f, 0.8f, Reflection.Dir8ToRad());

        internal SimPosition IceStartArea(Vector2 center, int group)
        {
            var behind = StartsBehind(group);
            var offset = IceOffset(3.5f, behind);
            var dir8 = behind ? Reflection : Reflection + 4;
            var lateral = PolarDir8(1, dir8 + 2);
            // 同轴与垂轴时，移动起滑区中心给残留留出通道。镜像背后的同轴区域还要留出第一刀的角度。
            if (ReflectionOnKnockbackAxis)
            {
                offset += lateral * 0.5f;
                if (behind)
                    return SimPosition.Ellipse(center + offset + PolarDir8(1.4f, dir8), 2, 1.7f, Reflection.Dir8ToRad());
            }
            else if (TrailCase == 2)
                offset -= lateral * (behind ? 0.75f : 0.45f);
            return SimPosition.Ellipse(center + offset, 2);
        }

        internal SimPosition RayGatherArea(Vector2 center, float hitboxRadius)
        {
            var side = IceOffset(3.5f, SecondSafeBehind);
            var radius = Math.Max(1, hitboxRadius + 0.5f);
            var radialTolerance = Math.Min(1.6f, radius - 0.5f);
            // 集合区对齐近战突进落点；半径 8.5 米时，径向 ±1.6 米、角度 ±3° 的外侧角点距中点约 1.67 米。
            return SimPosition.AnnularSector(center, radius, side.Heading(), radialTolerance, 3.Deg());
        }

        private SimPosition BaitArea(Vector2 center, int slot, bool marked, float radius, float radialTolerance, double angleTolerance)
        {
            var parity = (First % 2) ^ (marked ? 1 : 0);
            return SimPosition.AnnularSector(center, radius, (Cardinal[slot] + parity).Dir8ToRad(), radialTolerance, angleTolerance.Deg());
        }

        private const double GazeAt = 38.040;
        private const double IceFloorAt = 38.162;
        private const double FirstSlideAt = 41.49;
        private const double FirstSword = 44.529;
        private const double SecondSlideAt = 44.59;
        private const double SecondSword = 46.654;
        private const double BossAppearsAt = 50.247;
        private const double SlideDuration = 1.73;
        private const int StackRounds = 4;
        private static double StackHitAt(int wave) => 29.652 + 1.560 * wave;
        private static double PuddleSpawnAt(int wave) => 30.535 + 1.608 * wave;
        private static double PuddleFadeAt(int wave) => 41.259 + 1.566 * wave;
        private static double PuddleRemovalAt(int wave) => wave == StackRounds - 1 ? 48.982 : 44.579 + 1.602 * wave;
        private readonly bool[] _sliding = new bool[8];
        private SimActor _reflection;
        private bool _bossAppeared;
        private int _lateWalkBackSlot = -1;
        private float _rayHeading;

        private Vector2 ReflectionPoint => Center + PolarDir8(10, Reflection);
        private float ReflectionHeading => (float)(Reflection + 4).Dir8ToRad();
        private Vector2 GazePoint => Center + PolarDir8(20, Gaze);
        private float GazeHeading => (float)(Gaze + 4).Dir8ToRad();
        private static Vector2 SouthernLanding => Center + new Vector2(0, 5);

        protected override void PrepareAdditionalActors()
        {
            // 镜像提前在场中生成，显现时留在原位。
            _reflection = Scene.SpawnEnemy(Npcs.希瓦镜像, Center, 0);
        }

        protected override SimTimeline BuildExercise()
        {
            var timeline = new SimTimeline();
            AddOpening(timeline);
            AddKickAndIceMarkers(timeline);
            AddKnockbackAndFlowers(timeline);
            AddStackTrail(timeline);
            AddGazeAndIce(timeline);
            AddSwords(timeline);
            AddRay(timeline);
            timeline.At(63.55, Complete, "Diamond Dust and Hallowed Ray end");
            return timeline;
        }

        private void AddOpening(SimTimeline timeline)
        {
            foreach (var time in new[] { 52.290, 60.400, 63.388 })
                timeline.At(time, () => AttackTopEnmity(Actions.AutoAttack_P2), "Usurper of Frost auto-attack");
            timeline.At(0, () =>
            {
                Scene.ShivaP2.ActorMove(Scene.ShivaP2.Pos3D, πf, 90);
                Scene.ShivaP2.Cast(Actions.镜中显影, heading: πf);
            }, "Boss turns to the middle, Mirror Image cast");
            timeline.At(5.020, () => Scene.PlayMapEffect(0, 2, 1), "Mirror Image arena effect");
            timeline.At(5.091, () =>
            {
                Scene.ShivaP2.Cast(Actions.钻石星尘);
                Scene.ShivaP2.PlayVoice(8205523);
            }, "Diamond Dust cast and voice line");
            timeline.At(6.061, () =>
            {
                _reflection.PlayTimeline(4566);
                _reflection.SetEnemyListVisibility(true);
            }, "Shiva's reflection appears");
            timeline.At(9.111, () => Scene.PlayMapEffect(0, 8, 4), "Mirror Image arena effect ends");
        }

        private void AddKickAndIceMarkers(SimTimeline timeline)
        {
            for (var wave = 0; wave < 3; wave++)
            {
                var first = wave == 2 ? 6 : 2 * wave;
                var count = wave == 1 ? 4 : 2;
                AddIcicles(timeline, first, count, 12.704 + 4.0345 * wave, 21.709 + 3.9955 * wave);
            }
            var kick = Axe ? Actions.阔斧回旋踢 : Actions.镰形回旋踢;
            timeline.At(12.979, () =>
            {
                _reflection.ActorMove(_reflection.Pos3D, πf, 90);
                _reflection.BeginCast(kick, heading: πf);
                _reflection.NpcYell((ushort)(Axe ? 18187 : 18188));
                _reflection.PlayVoice(Axe ? 8205519u : 8205520u);
            }, "Reflection casts Axe Kick or Scythe Kick");
            timeline.At(13.165, () =>
            {
                Scene.ShivaP2.SetTargetable(false);
                foreach (var slot in Marked)
                    Icon(slot, 345);
                MoveAll(slot => KickArea(Center, slot), (15.5, 18.35), 19.78);
            }, "Boss untargetable, Frigid Stone markers and cone spots");
            timeline.At(13.247, () => Scene.ShivaP2.PlayTimeline(4581), "Boss vanishes");
            timeline.At(14.018, () => _reflection.SetModelAttributes(Npcs.希瓦镰踢部件), "Kick model");
            timeline.At(18.947, () =>
            {
                Scene.Run(AvoidFrom(Axe ? "Axe Kick" : "Scythe Kick (get in)", kick, _reflection));
                foreach (var slot in Marked)
                    Move(slot, IceMarkerArea(Center, slot), 21.02, 21.30, urgent: true);
            }, "Kick hits, Frigid Stones go out");
            timeline.At(19.751, () =>
            {
                光之海啸.Resolve(this, Center, Unmarked);
                foreach (var slot in Unmarked)
                    Move(slot, IceMarkerArea(Center, slot),
                        21.52, 21.72, urgent: true);
            }, "Four unmarked players bait cones, then dodge the first icicles");
            timeline.At(20.355, () => _reflection.SetModelAttributes(Npcs.光巫女.ModelAttributeFlags), "Reflection model back to normal");
        }

        private void AddKnockbackAndFlowers(SimTimeline timeline)
        {
            timeline.At(21.74, () => MoveAll(slot => KnockbackArea(Center, slot % 2), (23.8, 25), 28.42),
                "Both groups wait for Heavenly Strike");
            timeline.At(22.432, () => _reflection.ExecuteAt(Actions.跳跃_光, Scene.Ground(ReflectionPoint),
                (float)Reflection.Dir8ToRad()), "Reflection jumps to the edge");
            timeline.At(23.138, () => _reflection.ActorSetPos(new Vector3(ReflectionPoint, 0), ReflectionHeading), "Reflection lands");
            timeline.At(23.361, () => Scene.ShivaP2.ActorSetPos(new Vector3(Center, 0), 0), "Boss returns to the middle");
            foreach (var slot in Marked)
                timeline.At(21.288, 冰花.Build(this, slot));
            timeline.At(23.447, () => Scene.ShivaP2.PlayTimeline(7747), "Boss appears in the middle");
            timeline.At(23.768, () => _reflection.Cast(Actions.罪神圣_读条, heading: ReflectionHeading), "Sinbound Holy cast");
            timeline.At(25.582, HeavenlyStrike, "Heavenly Strike");
        }

        private void AddStackTrail(SimTimeline timeline)
        {
            timeline.At(28.43, () => MoveToStack(0), "First stack movement after the needles");
            timeline.At(28.704, () => Scene.ShivaP2.PlayTimeline(4581), "Boss vanishes again");
            timeline.At(30.761, () => Scene.ShivaP2.ActorSetPos(new Vector3(GazePoint, 0), GazeHeading), "Boss moves to the edge");
            timeline.At(30.847, () => Scene.ShivaP2.PlayTimeline(7747), "Boss appears at the edge");
            for (var i = 0; i < StackRounds; i++)
            {
                var wave = i;
                timeline.At(StackHitAt(wave), () =>
                {
                    ResolveStack(wave);
                    if (wave < StackRounds - 1)
                        MoveToStack(wave + 1);
                    else
                        MoveAll(slot => IceStartArea(Center, slot % 2), 37.60, FirstSlideAt, urgent: true);
                }, "Two Sinbound Holy stacks and ice puddles");
            }
        }

        private void AddGazeAndIce(SimTimeline timeline)
        {
            timeline.At(32.916, SwapArmor, "Ice and light forms swap, dialogue");
            timeline.At(37.73, FaceAway, "Bots look away from Shining Armor");
            timeline.At(GazeAt, ArmorEffects, "Frost Armor and Shining Armor");
            timeline.At(IceFloorAt, () =>
            {
                _reflection.SetModelAttributes(Npcs.希瓦冰面部件);
                Scene.PlayMapEffect(23, 32, 16);
            }, "Floor freezes");
            timeline.At(38.282, () =>
            {
                for (var slot = 0; slot < 8; slot++)
                    Status(slot, Statuses.冰面, 0x140);
            }, "Thin Ice on everyone");
            // 180° 同轴时本体脚下可能有冰圈，跳过读条前的随机穿场。
            if (!ReflectionOnKnockbackAxis)
                timeline.At(IceFloorAt + 1, () => TryExtraSlide(FirstSlideAt), "Random early slide one second after the ice");
        }

        private void AddIcicles(SimTimeline timeline, int first, int count, double castAt, double hitAt)
        {
            timeline.At(castAt, CastIcicles, "Icicle Impact tell");

            void CastIcicles()
            {
                for (var i = 0; i < count; i++)
                {
                    var dir8 = IcicleDirections[first + i];
                    var center = Center + PolarDir8(16, dir8);
                    Scene.NextDummy(center, (float)(dir8 + 4).Dir8ToRad())
                        .BeginCastUntargeted(Actions.冰柱冲击, new Vector3(center, 0));
                    var hit = AvoidArea("Icicle Impact", Actions.冰柱冲击, center, 0, MechanicFailureSeverity.Warning);
                    hit.Visual = result => Scene.NextDummy(center).ExecuteAt(Actions.冰柱冲击, Scene.Ground(center), result: result);
                    hit.ResolveAfter = hitAt - castAt;
                    Scene.Run(hit);
                }
            }
        }

        private void HeavenlyStrike()
        {
            Scene.ShivaP2.Execute(Actions.天降一击.OnKnockback(DodgeFlowers), heading: 0);

            // 强制移动开始后排队，队友实际落地就能向场边躲冰花。
            void DodgeFlowers()
                => MoveAll(slot => FlowerDodgeArea(Center, slot % 2), 28.24, 28.42, urgent: true);
        }

        private void MoveToStack(int wave)
            => MoveAll(slot => StackArea(Center, slot % 2, wave),
                StackHitAt(wave) - 0.12, StackHitAt(wave) + 0.02, urgent: true);

        private void ResolveStack(int wave)
        {
            Scene.Run(Stack(0));
            Scene.Run(Stack(1));

            AreaCheck Stack(int side)
            {
                var group = Enumerable.Range(0, 4).Select(index => side + 2 * index).ToArray();
                var hit = GroundHit("Sinbound Holy 4-player stack", Actions.罪神圣_分摊, 2 + side, group);
                hit.Visual += result => _icePuddles.Add(this, 2 * wave + side, result.Center,
                    PuddleSpawnAt(wave), PuddleFadeAt(wave), PuddleRemovalAt(wave));
                return hit;
            }
        }

        private void SwapArmor()
        {
            _reflection.BeginFormChange(Npcs.冰巫女);
            var shiva = Scene.ShivaP2;
            ShowDialogue(4, shiva);
            shiva.SetModelAttributes(Npcs.光巫女.ModelAttributeFlags);
            shiva.BeginFormChange(Npcs.光巫女);
            _reflection.SetFormStatus(Npcs.冰巫女);
            shiva.SetFormStatus(Npcs.光巫女);
        }

        private void FaceAway()
        {
            for (var slot = 0; slot < 8; slot++)
            {
                if (slot == Self)
                    continue;
                var actor = Scene.Party[slot];
                actor.SuspendBehavior(0.65);
                actor.ActorMove(actor.Pos3D, (float)GazePoint.HeadingTo(actor.Pos), 0);
            }
        }

        private void ArmorEffects()
        {
            Scene.NextDummy(ReflectionPoint, ReflectionHeading).Execute(Actions.冰霜护甲, heading: ReflectionHeading);
            var gaze = Scene.NextDummy(GazePoint, GazeHeading).Execute(Actions.闪光护甲);
            var hits = gaze.Hits;
            if (hits.Count == 0)
                return;
            var stun = Statuses.眩晕.Duration(10).Delay(0.237);
            foreach (var player in hits)
                player.Actor.RefreshStatus(stun, source: gaze.Caster);
            ApplyDamageDown(gaze, delay: stun.DelaySeconds);
            Scheduler.ScheduleRelativeToNode(stun.DelaySeconds, Stun, "No actions while stunned by Shining Armor", finishOnMechanicFailure: true);
            Report(MechanicError.Rule("Shining Armor", hits.Select(player => player.Slot), "You were looking at Shining Armor when it hit"));

            void Stun()
            {
                foreach (var player in hits)
                    player.Actor.SuspendBehavior(stun.Seconds);
            }
        }

        private void AddSwords(SimTimeline timeline)
        {
            var front = FrontFirst;
            var firstAction = front ? Actions.静寂的双剑技_读条 : Actions.闲寂的双剑技_读条;
            var secondAction = front ? Actions.静寂的双剑技_结算 : Actions.闲寂的双剑技_结算;
            timeline.At(41.020, () => _reflection.SetModelAttributes(Npcs.希瓦双剑部件), "Twin sword model");
            timeline.At(41.083, () =>
            {
                _reflection.BeginCast(firstAction, heading: SwordHeading(front));
                _reflection.NpcYell((ushort)(front ? 18189 : 18190));
                _reflection.PlayVoice(front ? 8205521u : 8205522u);
                Scene.ShivaP2.PlayTimeline(4581);
            }, "Twin sword hit 1 cast, boss vanishes");
            timeline.At(FirstSlideAt, () => SlideParty(front, SecondSlideAt), "Slide to the safe side of hit 1");
            timeline.At(FirstSword, () => ResolveSword(firstAction, front), "Twin sword hit 1");
            timeline.At(SecondSlideAt, () => SlideParty(SecondSafeBehind, BossAppearsAt), "Slide to the safe side of hit 2");
            timeline.At(45.291, () => _reflection.SetModelState(Npcs.希瓦双剑蓄力), "Twin sword hit 2 windup");
            timeline.At(46.595, () => _reflection.SetModelAttributes(Npcs.希瓦冰面部件), "Twin sword model back to normal");
            timeline.At(SecondSword, () =>
            {
                ResolveSword(secondAction, !front);
                TryExtraSlide(BossAppearsAt, walkBack: true);
            }, "Twin sword hit 2 and random extra slide");
            timeline.At(47.404, () => _reflection.SetModelState(Npcs.希瓦镜像.ModelState), "Twin sword stance ends");
            timeline.At(49.712, () =>
            {
                _reflection.PlayTimeline(4580);
                _reflection.SetEnemyListVisibility(false);
            }, "Reflection leaves");
            timeline.At(50.139, () =>
            {
                for (var slot = 0; slot < 8; slot++)
                    ClearStatus(slot, Statuses.冰面);
                Scene.PlayMapEffect(23, 0x40, 1);
                Scene.ShivaP2.ActorSetPos(new Vector3(Center, 0), πf);
                Scene.ShivaP2.SetTargetable(true);
            }, "Normal floor, boss back and targetable");
            timeline.At(BossAppearsAt, () =>
            {
                Scene.ShivaP2.PlayTimeline(7747);
                if (!Scene.ShivaP2.Entity.IsTargetable)
                    Scene.ShivaP2.SetTargetable(true);
                _bossAppeared = true;
                for (var slot = 0; slot < 8; slot++)
                    if (!_sliding[slot])
                        MoveToRay(slot);
            }, "Boss appears, Hallowed Ray spots on the same side");
            timeline.At(51.0, () => _reflection.Despawn(), "Remove Shiva's reflection");
        }

        private float SwordHeading(bool front) => front ? ReflectionHeading : (float)Reflection.Dir8ToRad();

        private void ResolveSword(ActionDef action, bool front)
        {
            // 两刀演出都朝分身正面，背后判定只调整伤害范围的方向。
            var hit = AvoidArea("Twin Stillness / Silence", action, ReflectionPoint, SwordHeading(front), MechanicFailureSeverity.Warning);
            Scene.Run(hit.From(_reflection, heading: ReflectionHeading));
        }

        private bool CanSlide(int slot)
        {
            if (slot == Self || _sliding[slot])
                return false;
            var actor = Scene.Party[slot];
            return actor.IsActive && !actor.MovementLocked && actor.Entity.Hp != 0;
        }

        private void TryExtraSlide(double holdUntil, bool walkBack = false)
        {
            if (MovementRandom.Next(3) != 0)
                return;
            var candidates = Enumerable.Range(0, 8).Where(CanSlide).ToArray();
            if (candidates.Length == 0)
                return;
            var slot = candidates[MovementRandom.Next(candidates.Length)];
            var behind = IsBehind(Center, Scene.Party[slot].Pos);
            if (walkBack)
                _lateWalkBackSlot = slot;
            Slide(slot, !behind, holdUntil);
        }

        private void SlideParty(bool behind, double holdUntil)
        {
            foreach (var slot in Enumerable.Range(0, 8).Where(CanSlide))
            {
                var actor = Scene.Party[slot];
                if (IsBehind(Center, actor.Pos) == behind)
                    actor.SuspendBehavior(Math.Max(0, holdUntil - Now));
                else
                    Slide(slot, behind, holdUntil);
            }
        }

        private void Slide(int slot, bool behind, double holdUntil)
        {
            var actor = Scene.Party[slot];
            actor.SuspendBehavior(Math.Max(SlideDuration, holdUntil - Now));
            var destination = new Vector3(IceArea(Center, slot, behind).Sample(MovementRandom), actor.Pos3D.Z);
            var heading = (float)actor.Pos.HeadingTo(new Vector2(destination.X, destination.Y));
            var xy = (uint)PacketCodec.EncodeUShortCoord(destination.X) << 16 | PacketCodec.EncodeUShortCoord(destination.Z);
            var zh = (uint)PacketCodec.EncodeUShortCoord(destination.Y) << 16 | PacketCodec.EncodeUShortHeading(heading);
            // 网络队友用 0xDF / 0xEF 播放滑冰，本机由冰面状态保留玩家控制。
            _sliding[slot] = true;
            actor.ActorControl(ActorControlCategory.PlayRemoteTimelineMove, xy, zh, 1, 3788);
            Scheduler.ScheduleAfter(SlideDuration, Land, "Slide landing", finishOnMechanicFailure: true);

            void Land()
            {
                _sliding[slot] = false;
                if (!actor.IsActive)
                    return;
                actor.ActorControl(ActorControlCategory.FinishTimelineMoveAtServerPosition);
                actor.ActorSetPos(destination, heading);
                if (!Scheduler.IsDrainingFailure && _bossAppeared)
                    MoveToRay(slot);
            }
        }

        private void MoveToRay(int slot)
        {
            if (slot == Self)
                return;
            var actor = Scene.Party[slot];
            if (!actor.IsActive || actor.Entity.Hp == 0)
                return;
            var melee = SimJobActions.For(actor.Job)?.Melee == true;
            if (melee && slot != _lateWalkBackSlot)
                actor.GapCloseForMechanic(Origin + 58.2);
            else
                Move(slot, RayGatherArea(Center, Scene.ShivaP2.Entity.HitboxRadius), (52.5, 55.8), 58.2);
        }

        private void AddRay(SimTimeline timeline)
        {
            timeline.At(52.409, () => Scene.ShivaP2.Cast(Actions.神圣射线_读条), "Hallowed Ray cast");
            timeline.At(57.942, () =>
            {
                // 射线特效跟随本体模型。结算前同步转向，判定使用同一朝向。
                _rayHeading = (float)Center.HeadingTo(Scene.Party[0].JudgementPosition);
                Scene.ShivaP2.ActorMove(Scene.ShivaP2.Pos3D, _rayHeading, 90);
            }, "Hallowed Ray locks its direction");
            timeline.At(58.068, ResolveRay, "Hallowed Ray line stack");

            void ResolveRay()
            {
                var group = Enumerable.Range(0, 8).ToArray();
                Scene.Run(AssignedArea("Hallowed Ray line stack", Actions.神圣射线_结算, Center, group, _rayHeading)
                    .From(Scene.ShivaP2, heading: _rayHeading));
            }
        }
    }
}
