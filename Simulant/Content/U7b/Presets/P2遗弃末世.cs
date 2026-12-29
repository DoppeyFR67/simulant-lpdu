using Simulant.Content.U7b.ActionDefs;
using Simulant.Content.U7b.StatusDefs;
using static Simulant.Content.U7b.Presets.ForsakenTiming;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Checks;
using static Simulant.Utils.Maths;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Simulation;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U7b.Presets
{
    [PhaseSelectionOrder(2.5)]
    internal sealed class P2遗弃末世 : SimPresetBase<Scene>
    {
        protected override Scene CreateScene(SimEntityManager entities) => new Scene(_host, entities);

        public override int TerritoryId => 1363;
        public override string Name => "P2 Forsaken";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 11, 13);
        public override PhaseData Phase => Scene.P2_2;
        public override WaymarkLayout Waymarks => Scene.Waymarks;
        public override int Level => 100;
        public override string Description =>
            "The usual CN strat: group A takes towers 1, 2, 3, 8 and group B takes 4, 5, 6, 7. In the options you can pick the spots for odd towers and how the players without a tower split up.\n\n" +
            "Baiting a cleave more than 30° off counts as a mistake. Bad cleave baits and cleave hits do not stop the mechanic, every other mistake does.";
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            Choice(nameof(Assignment), "Your marker", ForsakenAssignment.Random,
                "Sets your first marker and your tower group, everything else stays random. In the stack options, \"partner\" is the player paired with you.",
                (ForsakenAssignment.Random, "Fully random"),
                (ForsakenAssignment.GroupARandom, "Group A, random (1, 2, 3, 8)"),
                (ForsakenAssignment.GroupBRandom, "Group B, random (4, 5, 6, 7)"),
                (ForsakenAssignment.GroupAFan, "Group A, cone first"),
                (ForsakenAssignment.GroupACircle, "Group A, circle first"),
                (ForsakenAssignment.GroupAStackWithFan, "Group A, stack first, partner has cone"),
                (ForsakenAssignment.GroupAStackWithCircle, "Group A, stack first, partner has circle"),
                (ForsakenAssignment.GroupBFan, "Group B, cone first"),
                (ForsakenAssignment.GroupBCircle, "Group B, circle first")),
            Choice(nameof(HelpersByRole), "[Forsaken] Sides without tower", true,
                "For players who are not in a tower right now: who goes left and who goes right for the odd stacks, the cone baits and the even jumps.",
                (false, "Cone first left, circle first right"),
                (true, "Tanks and healers left, DPS right")),
            Choice(nameof(OptimizeMelee), "[Forsaken] Odd tower spots", false,
                (false, "Original (stacks on the sides)"),
                (true, "Melee uptime (stacks in front)")),
        };

        protected override int HelperCount => 10;
        private readonly ForsakenMarker[] _markers = new ForsakenMarker[8];
        private readonly List<int>[] _triggered = new List<int>[8];
        private readonly Vector2[] _cleaveOrigins = new Vector2[4];
        private readonly float[] _cleaveHeadings = new float[4];
        private int[] _jumpTargets;

        internal ForsakenAssignment Assignment { get; set; }

        internal bool HelpersByRole { get; set; }

        internal bool OptimizeMelee { get; set; }

        protected override void OnStart()
        {
            AssignPositions(Random, Self, Assignment, OptimizeMelee, HelpersByRole);

            for (var i = 0; i < 8; i++)
            {
                _markers[i] = InitialMarkers[i];
                _triggered[i] = new List<int>();
            }

            _host.LogSim($"[Forsaken] You are {Roles[Self]}, {(GroupA[Self] ? "group A (1, 2, 3, 8)" : "group B (4, 5, 6, 7)")}, first marker: {MarkerName(InitialMarkers[Self])}. The bots pick their own way and arrive in time.");

            // 开场全队按职能预站位；进入机制后只控制假队员，真实玩家自行走位。
            Scene.PrepareForsakenCasters();
            PositionParty(slot => InitialPosition(slot, SimJobActions.For(Scene.Party[slot].Job)?.Melee == true), Center);
            StartCombat(Scene.StartForsakenCombat, StartMechanic);
        }

        private void ApplyMarker(int slot, ForsakenMarker marker)
        {
            var actor = Scene.Party[slot];
            actor.RemoveStatus(Statuses.咏唱危机_分摊);
            actor.RemoveStatus(Statuses.咏唱危机_圆形);
            actor.RemoveStatus(Statuses.咏唱危机_扇形);

            if (marker == ForsakenMarker.None)
                return;

            var status = marker == ForsakenMarker.Stack ? Statuses.咏唱危机_分摊 :
                marker == ForsakenMarker.Circle ? Statuses.咏唱危机_圆形 : Statuses.咏唱危机_扇形;
            actor.SetStatus(status, source: Scene.ForsakenCasters[0]);
            Icon(slot, (uint)marker);
        }

        /// <summary>制裁之光结算时检查剩余层数，再显示本轮结果。</summary>
        private void CompleteMechanic(ActionResult hit)
        {
            var remaining = hit.Hits.Where(member => member.Actor.HasStatus(Statuses.咏唱危机)).Select(member => member.Slot).ToArray();
            if (remaining.Length != 0)
                Fail(MechanicError.Rule("Light of Judgment", remaining, "Still had stacks of Spell's Trouble when it hit")
                    .WithAttribution(remaining, "you did not use up all your stacks in the towers"));

            Complete();
        }

        private void ReportTowerFailure(int index, int tower, CheckResult result)
        {
            var round = Rounds[index];
            var expected = Enumerable.Range(0, 8).Where(slot => round.TowerBySlot[slot] == tower).ToArray();
            var error = result.DescribeFailure($"Tower {tower + 1} in set {index + 1}", expected);
            var noStacks = error.Actual.Where(slot => !Scene.Party[slot].HasStatus(Statuses.咏唱危机)).ToArray();
            // 实际塔范围已经确定；只把快照中存在却未入塔的分配队员视作个人漏踩。
            var missing = error.Missing.Where(slot => result.Snapshot.Members.Any(member => member.Slot == slot)).ToArray();

            if (missing.Length != error.Missing.Count)
                error.WithDetail("Some players who should take this tower were not found at the hit, so they do not count as missing it");

            if (noStacks.Length != 0)
                error.WithDetail("In the tower without stacks: " + string.Join(" ", noStacks.Select(slot => Roles[slot])));

            Report(error.WithAttribution(missing.Concat(error.Extra).Concat(noStacks),
                noStacks.Contains(Self) ? "you took a tower without having stacks" : null), result);
        }

        private MechanicError DescribeMarkerFailure(int index, int source, string description, ActionArea area,
            CheckResult result, int? baitSlot)
        {
            var positions = Rounds[index].Positions;
            var expectedHeading = 0f;
            var expectedTarget = source;
            var degrees = 0.0;

            if (baitSlot.HasValue)
            {
                expectedTarget = Enumerable.Range(0, positions.Length).Where(slot => slot != source)
                    .OrderBy(slot => Vector2.DistanceSquared(positions[source], positions[slot])).ThenBy(slot => slot).First();
                expectedHeading = (float)positions[source].HeadingTo(positions[expectedTarget]);
                // 比较同一轮世界坐标中的方向，取跨越正负 π 后的最小夹角。
                degrees = AngleBetween(expectedHeading, result.Heading).ToDeg();

                if (result.Success && degrees <= 30)
                    return null;
            }

            // 预设点位只用于推导解法名单；名单差异不足以确认是哪位队员移动有误。
            var expected = Enumerable.Range(0, positions.Length).Where(slot => (!baitSlot.HasValue || slot != source) &&
                area.Contains(positions[slot], positions[source], expectedHeading));
            var error = baitSlot.HasValue
                ? result.DescribeBaitFailure(description, expected, expectedTarget, baitSlot, source)
                : result.DescribeFailure(description, expected, source);

            if (degrees > 30)
                error.WithDetail(FormattableString.Invariant($"The cone was {degrees:0.0}° off the planned direction, more than 30°; ") +
                    $"it was baited by {Roles[baitSlot.Value]}, but {Roles[expectedTarget]} should bait it");

            return error;
        }

        private static string MarkerName(ForsakenMarker marker)
            => marker == ForsakenMarker.Stack ? "stack" : marker == ForsakenMarker.Fan ? "cone" : "circle";

        protected override string FormatFailure(MechanicError error) => TimedFailure("Forsaken", error);

        /// <summary>只检查人数和层数，后续点名按实际入塔者结算。</summary>
        private AreaCheck CreateTower(int index, int tower)
        {
            var round = Rounds[index];
            var mapIndex = round.TowerMapIndices[tower];
            return new AreaCheck($"Tower {tower + 1} in set {index + 1}", Actions.光之波动, round.TowerCenters[tower])
            {
                ResolveAfter = TowerHit(index) - TowerShow(index),
                RequiredPlayers = 2,
                Rule = players => players.Any(player => !player.Actor.HasStatus(Statuses.咏唱危机)) ? "Someone in the tower had no stacks of Spell's Trouble left" : null,
                Started = ShowTower,
                Visual = PlayTower,
                Failed = result => ReportTowerFailure(index, tower, result),
                Succeeded = RecordSoakers,
                Cleanup = _ => Scene.PlayMapEffect(mapIndex, 4)
            };

            void ShowTower(CheckContext context)
            {
                Scene.PlayMapEffect(mapIndex, 2);
                context.ScheduleAfter(3.03, () => Scene.PlayMapEffect(mapIndex, 8), "Tower animation switches");
            }

            void PlayTower(CheckResult result)
            {
                var caster = Scene.NextDummy(result.Center);
                if (result.Success)
                    caster.ExecuteUntargeted(Actions.光之波动, result: result);
                else
                    caster.ExecuteUntargeted(Actions.光之大波动, snapshot: result.Snapshot);
            }

            void RecordSoakers(CheckResult result)
            {
                var triggered = _triggered[index];
                foreach (var player in result.Participants)
                {
                    if (!triggered.Contains(player.Slot))
                        triggered.Add(player.Slot);

                    if (round.TowerBySlot[player.Slot] != tower)
                        _host.LogSim($"[Forsaken] {Roles[player.Slot]} took a different tower than planned. The sim goes on with the players who were really in the towers.");
                }
            }
        }

        private void ResolveSpells(int index)
        {
            var sources = _triggered[index].Where(slot => _markers[slot] != ForsakenMarker.None).ToArray();
            var remaining = sources.Length;
            if (remaining == 0)
                FinishSpells(index);
            foreach (var source in sources)
            {
                var spell = CreateSpell(index, source);
                spell.Succeeded = OnSuccess;
                Scene.Run(spell);
            }

            void OnSuccess(CheckResult result)
            {
                if (--remaining == 0)
                    FinishSpells(index);
            }
        }

        /// <summary>扇形按判定快照锁定引导者，演出朝向该队员的当前位置。</summary>
        private AreaCheck CreateSpell(int index, int source)
        {
            var marker = _markers[source];
            var fan = marker == ForsakenMarker.Fan;
            var action = marker == ForsakenMarker.Stack ? Actions.咏唱危机ꞏ驱动 : fan ? Actions.咏唱危机ꞏ波动 : Actions.咏唱危机ꞏ散碎;
            var name = $"Set {index + 1}: {MarkerName(marker)} on {Roles[source]}";
            int? baitSlot = null;
            var spell = new AreaCheck(name, action, centerSlot: source)
            {
                RequiredPlayers = marker == ForsakenMarker.Stack ? 3 : 1,
                Rule = CheckMagicHits,
                Visual = ShowSpell,
                Failed = result => Report(DescribeMarkerFailure(index, source, name, action.Area, result, baitSlot), result)
            };
            if (fan)
            {
                spell.Exclude = Scene.Party[source];
                spell.HeadingAtResolve = AimFan;
            }
            return spell;

            float AimFan(PartySnapshot snapshot)
            {
                var center = snapshot.Get(source).Position;
                var bait = snapshot.Nearest(center, Scene.Party[source])
                    ?? throw new InvalidOperationException("No player to bait the cone.");
                baitSlot = bait.Slot;
                return (float)center.HeadingTo(bait.Position);
            }

            void ShowSpell(CheckResult result)
            {
                var center = Scene.Party[source].Pos;
                var heading = baitSlot.HasValue ? (float)center.HeadingTo(Scene.Party[baitSlot.Value].Pos) : 0;
                Scene.NextDummy(center, heading).ExecuteUntargeted(action, result: result);

                // 人数也失败时，方向说明随 Failed 的中断提示一起发送。
                if (fan && result.Success)
                {
                    var error = DescribeMarkerFailure(index, source, name, action.Area, result, baitSlot);
                    if (error != null)
                        Report(error);
                }
            }
        }

        private void FinishSpells(int index)
        {
            // 只有本轮判定全部通过，才更新实际入塔者的层数与后续点名。
            var remaining = new string[MemberCount];
            for (var slot = 0; slot < MemberCount; slot++)
            {
                var soaked = _triggered[index].Contains(slot);
                var stacks = Scene.Party[slot].AdjustStatusStacks(Statuses.咏唱危机, soaked ? -1 : 0, source: Scene.ForsakenCasters[0]);
                remaining[slot] = Roles[slot] + ":" + stacks;
                if (soaked)
                {
                    _markers[slot] = stacks == 0 ? ForsakenMarker.None : Rounds[index].MarkersAfter[slot];
                    ApplyMarker(slot, _markers[slot]);
                }
            }
            _host.LogSim($"[Forsaken] Set {index + 1}/8 done. Stacks left: {string.Join(", ", remaining)}.");
        }

        /// <summary>本体取最近者，三个分身依次取第二至第四近者，不按动作包先后重新选人。</summary>
        private void SelectJumpTargets()
            => _jumpTargets = Scene.Snapshot().Nearest(Center, 4).Select(player => player.Slot).ToArray();

        /// <summary>圆形伤害以锁定目标为中心，施法者沿场中心到目标的方向停在目标前四米。</summary>
        private void ResolveJump(ForsakenRound round, int source)
        {
            var target = _jumpTargets[source];
            var actor = Scene.ForsakenCasters[source];
            var action = source == 0
                ? (round.FutureEnd ? Actions.未来终结_本体 : Actions.过去终结_本体)
                : (round.FutureEnd ? Actions.未来终结_分身 : Actions.过去终结_分身);
            var name = $"Set {round.Number}: jump on {Roles[target]}";
            Scene.Run(new AreaCheck(name, action, centerSlot: target)
            {
                RequiredPlayers = 1,
                Rule = CheckMagicHits,
                Failed = result => Report(result.DescribeFailure(name, new[] { target }, target), result),
                Visual = PlayJump
            });

            void PlayJump(CheckResult result)
            {
                // 落点在动作触发时锁定，延迟发送移动包时不再次追踪玩家。
                var targetPosition = Scene.Party[target].Pos;
                Center.MoveTowards(targetPosition, 4, out var landing);
                var position = new Vector3(landing, actor.Pos3D.Z);
                var heading = Distance(Center, targetPosition) > 0.0001f ? (float)Center.HeadingTo(targetPosition) : πf;
                actor.StopCasting();
                actor.Entity.ResetBaseTimeline();
                actor.FaceNetwork(heading);
                actor.Execute(action, Scene.Party[target], result: result);
                Scheduler.ScheduleAfter(0.65, () =>
                {
                    if (actor.IsActive)
                        actor.ActorMove(position, heading, 90);
                }, $"Set {round.Number}: jump {source + 1} lands", finishOnMechanicFailure: true);
            }
        }

        private void LockCleave(ForsakenRound round, int source)
        {
            var actor = Scene.ForsakenCasters[source];
            var snapshot = Scene.Snapshot();
            var origin = actor.Pos;
            var target = snapshot.Nearest(origin) ?? throw new InvalidOperationException("No player to bait the front / back cleave.");
            var heading = Vector2.DistanceSquared(origin, target.Position) < 0.0001f ? πf : (float)origin.HeadingTo(target.Position);
            var visualTarget = Scene.Party[target.Slot].Pos;
            var visualHeading = Vector2.DistanceSquared(origin, visualTarget) < 0.0001f ? π : origin.HeadingTo(visualTarget);

            // 判定和演出各自在原锁定时刻保存方向，读条期间均不继续追踪。
            actor.FaceNetwork((float)visualHeading);
            _cleaveOrigins[source] = origin;
            // 判定保存锁定的目标角度，不读取客户端尚在插值的当前朝向。
            _cleaveHeadings[source] = heading + (round.FutureEnd ? 0 : πf);
            actor.BeginCastUntargeted(round.FutureEnd ? Actions.消灭之脚_前方 : Actions.消灭之脚_后方);
        }

        private void ResolveCleave(ForsakenRound round, int source)
        {
            var action = round.FutureEnd ? Actions.消灭之脚_前方 : Actions.消灭之脚_后方;
            var side = round.FutureEnd ? "front cleave" : "back cleave";
            var name = $"Set {round.Number}: {side}";
            Scene.Run(new AreaCheck(name, action, _cleaveOrigins[source])
            {
                Heading = _cleaveHeadings[source],
                RequiredPlayers = 0,
                FailureSeverity = MechanicFailureSeverity.Warning,
                Failed = WarnCleave
            }.Untargeted(Scene.ForsakenCasters[source]));

            void WarnCleave(CheckResult result)
            {
                var error = result.DescribeFailure(name, Array.Empty<int>());
                error.WithAttribution(error.Actual, $"you did not dodge the {side}");
                _host.LogWarning(RecordMistake(error));
            }
        }

        private static string CheckMagicHits(IReadOnlyList<PartyMemberSnapshot> hits)
        {
            var repeated = hits.Where(hit => hit.Actor.HasStatus(Statuses.魔法受伤加重))
                .Select(hit => Roles[hit.Slot]).ToArray();
            return repeated.Length == 0 ? null :
                $"{string.Join(" ", repeated)} already had a magic vuln when hit. Check spots and markers for each hit";
        }

        private void StartMechanic()
        {
            BeginTimeline();
            var timeline = new SimTimeline();

            timeline.At(0, () =>
            {
                Scene.PlayMapEffect(0x11, 8);
                Scene.ForsakenCasters[0].CastUntargeted(Actions.遗弃末世);
            }, "Forsaken cast");

            timeline.At(6.961, () => Scene.PlayMapEffect(0x11, 2), "Forsaken arena effect");
            timeline.At(7.9, () => SetWeather(89, 2), "Forsaken weather");

            timeline.At(8.568, ApplyInitialMarkers, "Four stacks of Spell's Trouble and the first markers");

            for (var round = 0; round < 8; round++)
                AddTowerRound(timeline, round);

            for (var pair = 0; pair < 4; pair++)
                AddEndAttacks(timeline, pair);

            timeline.At(108.043, () => Scene.ForsakenCasters[0].CastUntargeted(Actions.制裁之光)
                .OnHit(CompleteMechanic), "Light of Judgment cast and stack check");

            // 使用显式原点，使移动的绝对截止时刻与整条机制轴一致。
            QueueFromOrigin(timeline, "Forsaken timeline starts");
        }

        /// <summary>场地动画开始时同步咏唱危机层数和首轮点名。</summary>
        private void ApplyInitialMarkers()
        {
            // 原始 101 行在 0x12 的动画 4 使用低位 1（00040001）。
            Scene.PlayMapEffect(0x12, 4, 1);
            for (var slot = 0; slot < 8; slot++)
            {
                Scene.Party[slot].SetStatus(Statuses.咏唱危机, 4, Scene.ForsakenCasters[0]);
                ApplyMarker(slot, _markers[slot]);
            }
        }

        private void AddTowerRound(SimTimeline timeline, int index)
        {
            var round = Rounds[index];
            timeline.At(TowerShow(index), () =>
            {
                Scene.Run(CreateTower(index, 0));
                Scene.Run(CreateTower(index, 1));
            }, $"2-player towers {index + 1}");

            // 奇数轮（第一轮除外）必须等前后刀全部锁面向；偶数轮则等待上一轮点名伤害结束。
            var earliest = TowerMovementAvailable(index);
            var latest = TowerArrival(index) - 0.5;
            var arrival = (Math.Max(earliest + 1.5, latest - 5), latest);
            timeline.At(earliest, () => MoveAll(round.SafePositions,
                arrival, SpellHit(index) + 0.1, northHeading: round.NorthHeading),
                $"Movement for set {index + 1}");
            timeline.At(SpellHit(index), () => ResolveSpells(index), $"Set {index + 1}: circle, cone and stack hit");
        }

        private void AddEndAttacks(SimTimeline timeline, int pair)
        {
            var round = Rounds[pair * 2 + 1];
            // 集合按下一轮塔的相对北布置；最后一轮集合与穿背使用场地正北。
            var northHeading = pair < 3 ? Rounds[pair * 2 + 2].NorthHeading : π;

            timeline.At(EndCast(pair), () =>
            {
                // 上轮跳跃已改变实际落点；新一轮通过收包恢复中心与朝北面向。
                Scene.ForsakenCasters[0].ActorMove(new Vector3(Center, Scene.ForsakenCasters[0].Pos3D.Z), πf);
                Scene.ForsakenCasters[0].CastUntargeted(round.FutureEnd ? Actions.未来终结_读条 : Actions.过去终结_读条);
            }, $"{(round.FutureEnd ? "Future" : "Past")}'s End cast {pair + 1}");

            timeline.At(RowMin(JumpHit, pair) - 0.09, ShowClones, $"Clones {pair + 1} appear");

            timeline.At(RowMin(JumpHit, pair), SelectJumpTargets, $"Jump {pair + 1} picks the four closest players");

            for (var caster = 0; caster < 4; caster++)
            {
                var source = caster;
                timeline.At(JumpHit(pair, caster), () => ResolveJump(round, source), $"Jump {pair + 1} hits, clone {caster + 1}");
                timeline.At(CleaveLock(pair, caster), () => LockCleave(round, source), $"All Things Ending {pair + 1} locks its direction, clone {caster + 1}");
                timeline.At(CleaveHit(pair, caster), () => ResolveCleave(round, source), $"All Things Ending {pair + 1} hits, clone {caster + 1}");

                if (caster != 0)
                {
                    timeline.At(CleaveHit(pair, caster) + 3, () => Scene.ForsakenCasters[source].PlayTimeline(0x1E39),
                        $"Clone {caster} leaves, jump {pair + 1}");
                    timeline.At(CleaveHit(pair, caster) + 4.5, () => Scene.ForsakenCasters[source].Entity.DisableDraw(),
                        $"Clone {caster} hidden, jump {pair + 1}");
                }
            }

            var lockAt = GatheringArrival(pair);
            timeline.At(SpellHit(pair * 2 + 1) + 0.15, () =>
                MoveAll(slot => round.GatheringPosition(SimJobActions.For(Scene.Party[slot].Job)?.Melee == true),
                    (lockAt - 2.5, lockAt - 0.5), RowMax(CleaveLock, pair), northHeading: northHeading),
                $"Gather for front / back cleave {pair + 1}");

            if (pair == 3 && round.FutureEnd)
            {
                var firstHit = RowMin(CleaveHit, pair);
                timeline.At(RowMax(CleaveLock, pair) + 0.1, () =>
                    MoveAll(slot => round.GatheringPosition(SimJobActions.For(Scene.Party[slot].Job)?.Melee == true, finalDodge: true),
                        (firstHit - 2, firstHit - 0.4), RowMax(CleaveHit, pair) + 0.2, northHeading: northHeading),
                    "Go through to the safe side after all four lock on");
            }
        }

        /// <summary>分身仍隐藏时初始化出场位置，出现后的跳跃落地使用 ActorMove。</summary>
        private void ShowClones()
        {
            foreach (var clone in Scene.ForsakenCasters.Skip(1))
            {
                clone.Pos = Center;
                clone.EnableDraw();
                clone.SetReadyToDraw();
            }
        }

        internal static readonly Vector2 Center = new Vector2(100, 100);
        internal const float TowerRadius = 4;
        internal const float SpellRadius = 5;
        internal const int MemberCount = 8;
        private static readonly Vector2[] LocalTowerCenters =
        {
            PolarDir8(8, 3), // 左下
            PolarDir8(8, 5), // 右下
        };

        private static readonly double InitialDirection = (-51).Deg();

        internal static SimPosition InitialPosition(int slot, bool melee)
        {
            if (slot < 0 || slot >= MemberCount)
                throw new ArgumentOutOfRangeException(nameof(slot), "The role index must be from 0 to 7.");

            var direction = slot < 4 ? InitialDirection : InitialDirection / 3;

            if (slot % 2 != 0)
                direction = -direction;

            return SimPosition.AnnularSector(Center, melee ? 5 : 7, direction, 1, Math.Abs(InitialDirection) / 6);
        }

        // 全部数组均使用 MT、ST、H1、H2、D1、D2、D3、D4 的零起始下标。
        private static readonly int[] Partners =
        {
            2, 3, 0, 1, 6, 7, 4, 5
        };
        private static readonly bool[] IsGroupAByRound =
        {
            true, true, true, false, false, false, false, true
        };

        // 三套布局都用相对坐标，数值最多保留两位小数。
        // 普通站位从半径 1 m 的圆向内收，沿塔边的站位用以塔心为圆心的扇环，最外缘的切向半宽最多 0.5 m。
        // 八人各自在范围内任意取点，踩塔者仍须在自己的塔内，闲人仍须在两塔外，离塔边至少 0.05 m。
        // 指定的扇形引导者须始终最近，且只有他吃扇形。分摊只打指定三人，钢铁只打自己。
        // 偶数轮离场心最近的四人须是四个闲人，各自的近点圆只打自己。
        private static readonly SimPosition[] OddSoakers =
        {
            SimPosition.Ellipse(new Vector2(-5.66f, 9.16f), 0.13f),
            SimPosition.Ellipse(new Vector2(2.2f, 6.5f), 0.39f),
            SimPosition.Ellipse(new Vector2(-6.3f, 4.7f), 0.3f),
            SimPosition.Ellipse(new Vector2(8.19f, 3.66f), 0.72f),
        };
        private static readonly SimPosition[] OddHelpers =
        {
            // 左侧闲人避开半场刀。右侧近战与左侧坦克点位镜像，远程从近战点沿右塔圆周退两米。
            SimPosition.Ellipse(new Vector2(-10.14f, 5.11f), 0.46f),
            SimPosition.Ellipse(new Vector2(-5.66f, 11.66f), 1),
            SimPosition.Ellipse(new Vector2(10.14f, 5.11f), 0.46f),
            SimPosition.Ellipse(new Vector2(9.94f, 7.08f), 0.37f),
        };
        private static readonly SimPosition[] OddMeleeSoakers =
        {
            SimPosition.Ellipse(new Vector2(-8, 8), 0.24f),
            SimPosition.Ellipse(new Vector2(8.13f, 8.13f), 0.45f),
            SimPosition.Ellipse(new Vector2(-4.95f, 4.95f), 0.38f),
            SimPosition.Ellipse(new Vector2(4.95f, 2.87f), 0.64f),
        };
        private static readonly SimPosition[] OddMeleeHelpers =
        {
            SimPosition.Ellipse(new Vector2(-2.45f, 2.45f), 0.48f),
            SimPosition.Ellipse(new Vector2(-9, 9), 0.28f),
            SimPosition.Ellipse(new Vector2(2.25f, 2.65f), 0.49f),
            SimPosition.Ellipse(new Vector2(2.65f, 2.25f), 0.49f),
        };
        private static readonly SimPosition[] EvenSoakers =
        {
            // 左塔两扇环相向偏转，外侧角边界分别经过原点位 (-9.51, 6.27)、(-8.30, 8.52)。
            SimPosition.AnnularSector(LocalTowerCenters[0], 3.65f, (-78.62).Deg(), 0.07f, 2.34.Deg()),
            SimPosition.AnnularSector(LocalTowerCenters[0], 3.65f, (-45.05).Deg(), 0.07f, 2.34.Deg()),
            SimPosition.Ellipse(new Vector2(4.71f, 7.72f), 0.31f),
            SimPosition.AnnularSector(LocalTowerCenters[1], 3.5f, 128.78.Deg(), 0.16f, 3.09.Deg()),
        };
        private static readonly SimPosition[] EvenHelpers =
        {
            SimPosition.Ellipse(new Vector2(-1.9f, -3.5f), 0.34f),
            SimPosition.AnnularSector(LocalTowerCenters[0], 4.5f, 142.97.Deg(), 0.17f, 2.56.Deg()),
            SimPosition.Ellipse(new Vector2(3.97f, -3.55f), 0.46f),
            SimPosition.AnnularSector(LocalTowerCenters[1], 4.5f, (-142.97).Deg(), 0.12f, 1.86.Deg()),
        };

        internal ForsakenMarker[] InitialMarkers { get; private set; }
        internal bool[] GroupA { get; private set; }
        internal ForsakenRound[] Rounds { get; private set; }

        /// <summary>按预设选项分配八轮塔。初始北向从正北顺时针计数，塔每轮转过 45 度（数据源：宝宝椅触发器）。</summary>
        internal void AssignPositions(Random random, int selfSlot = 0,
            ForsakenAssignment assignment = ForsakenAssignment.Random, bool optimizeMelee = false, bool helpersByRole = true)
        {
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            if (selfSlot < 0 || selfSlot >= MemberCount)
                throw new ArgumentOutOfRangeException(nameof(selfSlot), "The role index must be from 0 to 7.");

            // 初始点名只有 32 种合法组合：TH/DPS 扇形钢铁互换，各自再抽一人分摊。
            // 先筛选再等概率抽取，避免反复重抽，也不偏向点名种类较多的 A 组。
            var candidates = (
                from fan in new[]
                {
                    true,
                    false
                }

                from support in Enumerable.Range(0, 4)
                from damage in Enumerable.Range(4, 4)
                where MatchesAssignment(assignment, selfSlot, fan, support, damage)
                select (SupportFan: fan, SupportStack: support, DamageStack: damage)).ToArray();
            var initial = candidates[random.Next(candidates.Length)];
            var supportFan = initial.SupportFan;
            var markers = Enumerable.Range(0, MemberCount)
                .Select(slot => (slot < 4) == supportFan ? ForsakenMarker.Fan : ForsakenMarker.Circle)
                .ToArray();
            var supportStack = initial.SupportStack;
            var damageStack = initial.DamageStack;
            markers[supportStack] = markers[damageStack] = ForsakenMarker.Stack;

            var coneStack = supportFan ? supportStack : damageStack;
            var circleStack = supportFan ? damageStack : supportStack;
            var activeA = new[]
            {
                Partners[coneStack],
                Partners[circleStack],
                coneStack,
                circleStack
            };
            var groupA = Enumerable.Range(0, MemberCount).Select(activeA.Contains).ToArray();
            var activeB = Enumerable.Range(0, MemberCount).Where(slot => !groupA[slot])
                .OrderBy(slot => MarkerOrder(markers[slot])).ThenBy(slot => slot).ToArray();
            var stacks = Enumerable.Repeat(4, MemberCount).ToArray();
            var initialNorth = random.Next(8);
            var rotation = random.Next(2) == 0 ? -1 : 1;
            var oddSoakers = optimizeMelee ? OddMeleeSoakers : OddSoakers;
            var oddHelpers = optimizeMelee ? OddMeleeHelpers : OddHelpers;
            InitialMarkers = (ForsakenMarker[])markers.Clone();
            GroupA = groupA;
            Rounds = new ForsakenRound[8];

            for (var index = 0; index < Rounds.Length; index++)
            {
                var odd = index % 2 == 0;
                var active = IsGroupAByRound[index] ? activeA : activeB;
                var north = Mod(initialNorth + rotation * index, 8);
                var localPositions = new SimPosition[MemberCount];
                var towerBySlot = Enumerable.Repeat(-1, MemberCount).ToArray();

                for (var slot = 0; slot < MemberCount; slot++)
                {
                    var positionIndex = Array.IndexOf(active, slot);

                    if (positionIndex < 0)
                    {
                        // 按初始点名分边时，扇形组在左、钢铁组在右；组内仍是 T/近战在前、H/远程在后。
                        var helperIndex = slot / 2;

                        if (!helpersByRole && !supportFan)
                            helperIndex = (helperIndex + 2) % 4;

                        localPositions[slot] = (odd ? oddHelpers : EvenHelpers)[helperIndex];
                        continue;
                    }

                    localPositions[slot] = (odd ? oddSoakers : EvenSoakers)[positionIndex];
                    towerBySlot[slot] = odd ? positionIndex % 2 : positionIndex / 2;
                }

                var beforeMarkers = (ForsakenMarker[])markers.Clone();
                var beforeStacks = (int[])stacks.Clone();
                var nextMarkers = odd
                    ? new[]
                {
                    ForsakenMarker.Fan,
                    ForsakenMarker.Fan,
                    ForsakenMarker.Circle,
                    ForsakenMarker.Circle
                }

                : new[]
                {
                    ForsakenMarker.Fan,
                    ForsakenMarker.Circle,
                    ForsakenMarker.Stack,
                    ForsakenMarker.Stack
                };
                AssignmentRandom.Shuffle(nextMarkers, random);

                for (var i = 0; i < active.Length; i++)
                {
                    var slot = active[i];
                    stacks[slot]--;
                    markers[slot] = stacks[slot] == 0 ? ForsakenMarker.None : nextMarkers[i];
                }

                // 同类头标以刚才踩塔时的左右顺序决定下一次的位置，不再按职业重新排序。
                var nextActive = active.OrderBy(slot => MarkerOrder(markers[slot]))
                    .ThenBy(slot => localPositions[slot].Midpoint().X).ThenBy(slot => slot).ToArray();

                if (IsGroupAByRound[index])
                    activeA = nextActive;
                else
                    activeB = nextActive;

                var future = !odd && random.Next(2) == 0;
                var baitDir8 = index == 7 ? 0 : -(north + rotation) + (future ? 0 : 4);
                var bait = Center + PolarDir8(8, baitDir8);
                Rounds[index] = new ForsakenRound(
                    index + 1, north, (int[])active.Clone(), towerBySlot,
                    localPositions.Select(position => position.WithPosition(Transform(position.Pos, north))).ToArray(),
                    LocalTowerCenters.Select(position => Transform(position, north)).ToArray(),
                    new[]
                {
                    (byte)(Mod(5 + north, 8) + 1), (byte)(Mod(3 + north, 8) + 1)
                },
                    beforeMarkers, (ForsakenMarker[])markers.Clone(), beforeStacks, (int[])stacks.Clone(),
                    future, bait, index == 7 && future ? Center + new Vector2(0, 5) : bait);
            }

        }

        private static bool MatchesAssignment(ForsakenAssignment assignment, int slot, bool supportFan, int supportStack, int damageStack)
        {
            var stack = slot == supportStack || slot == damageStack;
            var groupA = stack || Partners[slot] == supportStack || Partners[slot] == damageStack;
            var fanGroup = (slot < 4) == supportFan;

            switch (assignment)
            {
                case ForsakenAssignment.Random:
                    return true;
                case ForsakenAssignment.GroupARandom:
                    return groupA;
                case ForsakenAssignment.GroupBRandom:
                    return !groupA;
                case ForsakenAssignment.GroupAFan:
                    return groupA && !stack && fanGroup;
                case ForsakenAssignment.GroupACircle:
                    return groupA && !stack && !fanGroup;
                case ForsakenAssignment.GroupAStackWithFan:
                    return stack && fanGroup;
                case ForsakenAssignment.GroupAStackWithCircle:
                    return stack && !fanGroup;
                case ForsakenAssignment.GroupBFan:
                    return !groupA && fanGroup;
                case ForsakenAssignment.GroupBCircle:
                    return !groupA && !fanGroup;
                default:
                    throw new ArgumentOutOfRangeException(nameof(assignment), "Unknown marker option for Forsaken.");
            }
        }

        /// <summary>局部坐标的上方为 Boss，左右塔位于下方；返回游戏水平 XY 坐标。</summary>
        internal static Vector2 Transform(Vector2 position, int northDirection)
            => Center + position.RotateDir(-northDirection, 8);

        private static int MarkerOrder(ForsakenMarker marker) => marker == ForsakenMarker.Fan ? 0 : marker == ForsakenMarker.Circle ? 1 : 2;
    }

    /// <summary>以 BABC 开始读条为零点的机制时间轴。</summary>
    internal static class ForsakenTiming
    {
        // 每组包含两轮塔，强制移动前后两轮各有自己的起始时刻。
        private const double TowerPairInterval = 21.027;
        internal static double TowerShow(int index) => (index % 2 == 0 ? 10.047 : 20.072) + TowerPairInterval * (index / 2);
        internal static double TowerHit(int index) => (index % 2 == 0 ? 20.183 : 30.215) + TowerPairInterval * (index / 2);
        internal static double SpellHit(int index) => (index % 2 == 0 ? 20.851 : 30.860) + TowerPairInterval * (index / 2);
        internal static double EndCast(int pair) => 23.140 + 20.928 * pair;

        private const double FirstCleaveSpacing = 0.0447;
        internal static double JumpHit(int pair, int source) => JumpHits[pair, source];
        internal static double CleaveLock(int pair, int source) => pair == 0
            ? 36.079 - FirstCleaveSpacing * source : LaterCleaveLocks[pair - 1, source];
        internal static double CleaveHit(int pair, int source) => pair == 0
            ? 41.0373 - FirstCleaveSpacing * source : LaterCleaveHits[pair - 1, source];

        // 二维数组的来源下标始终为本体、复制体一、复制体二、复制体三。
        private static readonly double[,] JumpHits =
        {
            {
                29.835,
                29.789,
                29.879,
                29.923
            },
            {
                50.713,
                50.891,
                50.757,
                50.757
            },
            {
                71.626,
                71.671,
                71.805,
                71.671
            },
            {
                92.799,
                92.576,
                92.620,
                92.620
            },
        };
        private static readonly double[,] LaterCleaveLocks =
        {
            {
                56.955,
                56.999,
                56.999,
                56.779
            },
            {
                77.862,
                77.682,
                77.907,
                77.907
            },
            {
                99.015,
                98.656,
                98.611,
                98.836
            },
        };
        private static readonly double[,] LaterCleaveHits =
        {
            {
                61.912,
                61.955,
                61.955,
                61.777
            },
            {
                82.852,
                82.674,
                82.897,
                82.897
            },
            {
                103.976,
                103.618,
                103.573,
                103.797
            },
        };

        // 偶数轮跳跃早于踩塔；全队必须先就位，避免跑动中的踩塔者误接近点圆。
        internal static double TowerPositionSnapshot(int index) => index % 2 == 0
            ? TowerHit(index) : Math.Min(TowerHit(index), RowMin(JumpHit, index / 2));
        internal static double TowerArrival(int index) => index > 0 && index % 2 == 0
            ? Math.Min(TowerHit(index), RowMin(CleaveHit, index / 2 - 1))
            : TowerPositionSnapshot(index);
        // 这里只声明机制允许离开和要求到位的时刻，具体何时出发、提前多久到达由实体决定。
        internal static double TowerMovementAvailable(int index) => index == 0 ? 8.7 : index % 2 == 0
            ? RowMax(CleaveLock, index / 2 - 1) + 0.01 : SpellHit(index - 1) + 0.15;
        internal static double GatheringArrival(int pair) => RowMin(CleaveLock, pair);
        internal static double RowMin(Func<int, int, double> time, int pair) => Enumerable.Range(0, 4).Min(source => time(pair, source));
        internal static double RowMax(Func<int, int, double> time, int pair) => Enumerable.Range(0, 4).Max(source => time(pair, source));
    }

    internal enum ForsakenMarker : ushort
    {
        None = 0,
        Stack = 0x2CB,
        Circle = 0x2CC,
        Fan = 0x2CD,
    }

    /// <summary>自己的初始点名限制；其余分配仍从符合机制规则的组合中随机选择。</summary>
    internal enum ForsakenAssignment
    {
        [RandomEnum(GroupARandom, GroupBRandom)]
        Random,
        [RandomEnum(GroupAFan, GroupACircle, GroupAStackWithFan, GroupAStackWithCircle)]
        GroupARandom,
        [RandomEnum(GroupBFan, GroupBCircle)]
        GroupBRandom,
        GroupAFan,
        GroupACircle,
        GroupAStackWithFan,
        GroupAStackWithCircle,
        GroupBFan,
        GroupBCircle,
    }

    /// <summary>一轮塔的头标、层数和固定解法站位；不包含任何原生实体或计时器。</summary>
    internal sealed class ForsakenRound
    {
        internal int Number { get; }
        internal int NorthDirection { get; }
        /// <summary>本轮相对北在场地中的 ACT 朝向；点位范围使用它解释相对角度。</summary>
        internal double NorthHeading => (-NorthDirection).Dir8ToRad();
        internal int[] Soakers { get; }
        internal int[] TowerBySlot { get; }
        /// <summary>实际移动使用的容差范围；角度相对于 NorthHeading，不随中心坐标重复旋转。</summary>
        internal SimPosition[] SafePositions { get; }
        /// <summary>范围的代表落点，仅用于顺位、解法名单与诊断；不作为随机落点缓存。</summary>
        internal Vector2[] Positions { get; }
        internal Vector2[] TowerCenters { get; }
        internal byte[] TowerMapIndices { get; }
        internal ForsakenMarker[] MarkersBefore { get; }
        internal ForsakenMarker[] MarkersAfter { get; }
        internal int[] StacksBefore { get; }
        internal int[] StacksAfter { get; }
        internal bool FutureEnd { get; }
        internal Vector2 BaitPosition { get; }
        internal Vector2 FinalDodgePosition { get; }

        /// <summary>前三次按下一轮塔的相对北集合，最后一次按场地正北；最终前刀单独去背面圆形范围。</summary>
        internal SimPosition GatheringPosition(bool melee, bool finalDodge = false)
        {
            if (Number == 8 && FutureEnd && finalDodge)
                return SimPosition.Ellipse(FinalDodgePosition, 3);

            var heading = Number == 8 || FutureEnd ? π : 0;
            return SimPosition.AnnularSector(P2遗弃末世.Center, melee ? 8 : 9.5f, heading, melee ? 1 : 1.5f, 8.Deg());
        }

        internal ForsakenRound(int number, int northDirection, int[] soakers, int[] towerBySlot,
            SimPosition[] safePositions, Vector2[] towerCenters, byte[] towerMapIndices,
            ForsakenMarker[] markersBefore, ForsakenMarker[] markersAfter, int[] stacksBefore, int[] stacksAfter,
            bool futureEnd, Vector2 baitPosition, Vector2 finalDodgePosition)
        {
            Number = number;
            NorthDirection = northDirection;
            Soakers = soakers;
            TowerBySlot = towerBySlot;
            SafePositions = safePositions;
            Positions = safePositions.Select(position => position.Midpoint(NorthHeading)).ToArray();
            TowerCenters = towerCenters;
            TowerMapIndices = towerMapIndices;
            MarkersBefore = markersBefore;
            MarkersAfter = markersAfter;
            StacksBefore = stacksBefore;
            StacksAfter = stacksAfter;
            FutureEnd = futureEnd;
            BaitPosition = baitPosition;
            FinalDodgePosition = finalDodgePosition;
        }
    }
}
