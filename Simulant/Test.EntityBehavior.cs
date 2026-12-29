using Simulant.Game.Data;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using ActionRow = Lumina.Excel.Sheets.Action;
using static Simulant.Utils.Maths;

namespace Simulant
{
    internal partial class Test
    {
        private const uint EntityTestActionId = 0x299E; // 流体摆动：3.5 秒读条、90 度扇形预兆。
        private readonly object _entityTestGate = new object();
        private EntityBehaviorRun _entityBehaviorRun;

        // 一次测试的资源集中保存，停止时只回收本次生成的角色。
        private sealed class EntityBehaviorRun
        {
            public SimScheduler Scheduler;
            public SimEntityManager Entities;
            public readonly List<SimActor> Actors = new List<SimActor>();
            public int Checks;
            public int CleanupErrors;
            public int StoppingThreadId;
            public bool CleanupCompleted;
        }

        private void ToggleEntityBehaviorTest(EntityTestKind kind)
        {
            EntityBehaviorRun previous;

            lock (_entityTestGate)
                previous = _entityBehaviorRun;

            if (previous != null)
            {
                StopEntityBehaviorTest(previous, "Stopped by hand");
                return;
            }

            EnsureEntityTestReady();
            var castTime = 0f;

            if (kind == EntityTestKind.NetworkNpc)
            {
                if (!GameDataService.Instance.GetSheet<ActionRow>().TryGetRow(EntityTestActionId, out var action) ||
                    (action.Cast100ms / 10f) < 3 || action.Omen.RowId == 0 || unchecked((int)action.AnimationEnd.RowId) < 0)
                    throw new InvalidOperationException("The test action Fluid Swing is not complete. It needs a cast, a tell and an end animation.");

                castTime = (action.Cast100ms / 10f);
            }

            var run = new EntityBehaviorRun();

            run.Scheduler = new SimScheduler((ex, node) =>
            {
                try
                {
                    _host.LogError($"[Entity test] Step \"{node}\" failed: {ex}");
                }
                finally
                {
                    StopEntityBehaviorTest(run, "Stopped by an error");
                }
            });

            run.Entities = new SimEntityManager(_host.EntitySpawner, ex =>
            {
                run.CleanupErrors++;
                _host.LogError("[Entity test] Could not remove an entity: " + ex);
            })
            {
                Scheduler = run.Scheduler,
                PlayerBehavior = _host.Configuration.SimulatedParty.Copy()
            };

            try
            {
                lock (_entityTestGate)
                {
                    EnsureEntityTestReady();

                    if (_entityBehaviorRun != null)
                        throw new InvalidOperationException("An entity test is already running.");

                    _entityBehaviorRun = run;

                    if (kind == EntityTestKind.NetworkParty)
                    {
                        run.Scheduler.Schedule(0, () => BeginPartyTest(run), "Spawn party list test characters");
                        LogEntityTest(run, "Party list test started. Spawns seven bots and one NPC, shows a party of eight and checks HP, statuses and aggro step by step. It stays for 30 seconds once the list is ready. Click \"Debug\" again to stop.");
                    }
                    else if (kind == EntityTestKind.NetworkPlayer)
                    {
                        run.Scheduler.Schedule(0, () => BeginNetworkPlayerTest(run), "Spawn network bots");
                        LogEntityTest(run, "Network player test started. Spawns a Paladin, a White Mage and a Pictomancer to check job gear, copied looks, targeting, movement and removal. Click \"Debug\" again to stop.");
                    }
                    else if (kind == EntityTestKind.NetworkNpc)
                    {
                        run.Scheduler.Schedule(0, () => BeginNetworkEntityTest(run, castTime), "Spawn network test character");
                        LogEntityTest(run, "Network spawn test started. Checks the battle list, ActorControl, ActorMove, removal and spawning again. Click \"Debug\" again to stop. Shift-click runs the old local test with three entities.");
                    }
                    else
                    {
                        run.Scheduler.Schedule(0, () => BeginEntityMovementTest(run), "Spawn and move test characters");
                        LogEntityTest(run, "Local spawn and movement test started. Watch the three entities in front of you. Left and right are seen from your first facing. Click \"Debug\" again to stop.");
                    }

                    run.Scheduler.Start();
                }
            }
            catch
            {
                StopEntityBehaviorTest(run, "Could not start");
                // 启动前置检查失败时，本次状态可能尚未登记。
                run.Scheduler.Dispose();
                run.Entities.Clear();
                throw;
            }
        }

        private void EnsureEntityTestReady()
        {
            _host.EnsureDebugAllowed();

            if (!_host.GameDataReady)
                throw new InvalidOperationException("Wait for the game data to load, then run the entity test.");
        }

        private void BeginEntityMovementTest(EntityBehaviorRun run)
        {
            EnsureEntityTestReady();
            var player = _host.EntityProvider.GetMyself();

            if (player == null || !player.IsAlive)
                throw new InvalidOperationException("Could not find your character, so there is no spot for the test.");

            var origin = player.Pos3D;
            var heading = player.Heading;
            var forward = UnitVector(heading);
            // 水平坐标的第二轴指向南；面向南时，角色右侧应为西（负 X）。
            var right = forward.RotateDir(-1, 4);
            var center = new Vector2(origin.X, origin.Y) + forward * 5;

            for (var i = 0; i < 3; i++)
            {
                var actor = run.Entities.SpawnBNpc(4909, 3765, 90);
                run.Actors.Add(actor);
                var start = center + right * ((i - 1) * 8);
                actor.Pos3D = new Vector3(start, origin.Z);
                actor.Heading = heading;
                actor.SetReadyToDraw();
                actor.EnableDraw();
                LogEntityTest(run, FormattableString.Invariant($"Character {(char)('A' + i)}: entity {actor.Id:X8}, start ({start.X:0.00}, {start.Y:0.00})."));
            }

            var a = run.Actors[0];
            var b = run.Actors[1];
            var c = run.Actors[2];
            var targetA = a.Pos + forward * 10;
            var targetB = b.Pos + forward * 10;
            b.Heading = heading + 90f.Deg();
            var preservedHeading = b.Heading;
            var movementStartedAt = run.Scheduler.ElapsedSeconds;
            var aArrived = false;
            var bArrived = false;
            var stopVerified = false;
            var arrivalTimeout = run.Scheduler.ScheduleAfter(12, () =>
            {
                throw new TimeoutException("Entity test timed out: not every character arrived.");
            }, "Timeout while waiting for arrivals");
            Action tryFinishMovement = () =>
            {
                if (!aArrived || !bArrived || !stopVerified)
                    return;

                arrivalTimeout.Cancel();
                CheckEntityTest(run, Distance(a.Pos, targetA) < 0.05f &&
                    Distance(b.Pos, targetB) < 0.05f, "New target and normal movement both arrive at the right spot");
                CheckEntityTest(run, AngleBetween(b.Heading, preservedHeading) < 0.01, "Movement keeps the set facing");

                foreach (var actor in run.Actors)
                    CheckEntityTest(run, Math.Abs(actor.Pos3D.Z - origin.Z) < 0.05f, "Movement keeps the height");

                StopEntityBehaviorTest(run, "Local movement test done");
            };
            a.MoveTo(targetA, 2, animationId: 13);

            b.MoveTo(targetB, 4, faceMovement: false, animationId: 13, onArrived: () =>
            {
                bArrived = true;
                LogEntityTest(run, FormattableString.Invariant($"B arrived after {run.Scheduler.ElapsedSeconds - movementStartedAt:0.00} s at ({b.Pos.X:0.00}, {b.Pos.Y:0.00})."));
                tryFinishMovement();
            });

            c.MoveTo(c.Pos + forward * 10, 1.5f, animationId: 13);
            LogEntityTest(run, "A (left) changes its target on the way. B (middle) moves forward and keeps its facing. C (right) stops after one second. B moves 10 units at speed 4, which should take 2.50 s.");

            run.Scheduler.ScheduleAfter(1, () =>
            {
                targetA += right * 4;

                a.MoveTo(targetA, 4, animationId: 13, onArrived: () =>
                {
                    aArrived = true;
                    LogEntityTest(run, FormattableString.Invariant($"A arrived after {run.Scheduler.ElapsedSeconds - movementStartedAt:0.00} s at ({a.Pos.X:0.00}, {a.Pos.Y:0.00})."));
                    tryFinishMovement();
                });

                c.StopMoving();
                var stoppedPosition = c.Pos3D;
                LogEntityTest(run, FormattableString.Invariant($"A has a new target. C stopped at ({stoppedPosition.X:0.00}, {stoppedPosition.Y:0.00})."));

                run.Scheduler.ScheduleAfter(0.5, () =>
                {
                    CheckEntityTest(run, !c.IsMoving && Vector3.Distance(c.Pos3D, stoppedPosition) < 0.05f,
                        "Position stays the same after stopping");
                    stopVerified = true;
                    tryFinishMovement();
                }, "Check the stop");
            }, "Change a target on the way and stop the third character");
        }

        private void LogEntityTest(EntityBehaviorRun run, string message)
            => _host.LogRuntime(FormattableString.Invariant($"[Entity test] {run.Scheduler.ElapsedSeconds:0.00} s: {message}"));

        private void CheckEntityTest(EntityBehaviorRun run, bool condition, string description)
        {
            if (!condition)
                throw new InvalidOperationException("Entity test failed: " + description);

            run.Checks++;
            LogEntityTest(run, "Passed: " + description);
        }

        internal void StopEntityBehaviorTest() => StopEntityBehaviorTest(null, "Plugin stopped or scene changed");

        internal bool HasPendingEntityTestCleanup
        {
            get
            {
                lock (_entityTestGate)
                    return _entityBehaviorRun != null && !_entityBehaviorRun.Scheduler.IsRunning &&
                        _entityBehaviorRun.Entities.HasPendingCleanup;
            }
        }

        private void StopEntityBehaviorTest(EntityBehaviorRun expected, string reason)
        {
            EntityBehaviorRun run;
            var waitForWorkerOnly = false;

            lock (_entityTestGate)
            {
                run = _entityBehaviorRun;

                if (run == null || (expected != null && !ReferenceEquals(run, expected)))
                    return;

                if (run.StoppingThreadId != 0)
                {
                    // 外部线程停止时可能正在等待本回调退出；调度线程和重入的清理线程不能反向等待。
                    if (run.Scheduler.IsSchedulerThread || run.StoppingThreadId == Thread.CurrentThread.ManagedThreadId)
                        return;

                    while (!run.CleanupCompleted)
                        Monitor.Wait(_entityTestGate);

                    waitForWorkerOnly = true;
                }
                else
                {
                    run.StoppingThreadId = Thread.CurrentThread.ManagedThreadId;
                    run.CleanupCompleted = false;
                }
            }

            if (waitForWorkerOnly)
            {
                // 清理可能由调度线程自己完成；外部停止还需等当前回调真正退出。
                run.Scheduler.Dispose();
                return;
            }

            // 不能持锁等待线程：正在执行的完成/异常回调也会进入停止入口。
            var previousCleanupErrors = run.CleanupErrors;

            try
            {
                try
                {
                    run.Scheduler.Dispose();
                }
                finally
                {
                    run.Entities.Clear();
                }

                var clean = !run.Scheduler.IsRunning && run.Scheduler.PendingCount == 0 &&
                    !run.Entities.HasPendingCleanup && run.CleanupErrors == previousCleanupErrors;

                foreach (var actor in run.Actors)
                    clean &= !actor.IsActive && !actor.IsMoving;

                if (!clean)
                    _host.LogError($"[Entity test] {reason}, but the cleanup check failed, with {run.CleanupErrors - previousCleanupErrors} removal errors. " +
                        "If entities are left, click Debug again or remove them to retry.");
                else
                    LogEntityTest(run, $"{reason}. {run.Checks} checks passed, timeline and movement are cleaned up. Look for leftover entities or tells yourself.");
            }
            finally
            {
                lock (_entityTestGate)
                {
                    run.CleanupCompleted = true;
                    run.StoppingThreadId = 0;

                    if (ReferenceEquals(_entityBehaviorRun, run) && !run.Entities.HasPendingCleanup)
                        _entityBehaviorRun = null;

                    Monitor.PulseAll(_entityTestGate);
                }
            }
        }
    }
}
