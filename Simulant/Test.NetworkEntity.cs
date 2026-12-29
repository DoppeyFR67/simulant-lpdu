using Simulant.Core.Entity;
using Simulant.Game;
using Simulant.Game.FFCS.Client.Game.Character;
using Simulant.Game.FFCS.Client.Game.Object;
using Simulant.Simulation.Runtime;
using System;
using System.Numerics;
using static Simulant.Utils.Maths;

namespace Simulant
{
    internal partial class Test
    {
        private void BeginNetworkEntityTest(EntityBehaviorRun run, float castTime)
        {
            EnsureEntityTestReady();
            var player = _host.EntityProvider.GetMyself();

            if (player == null || !player.IsAlive)
                throw new InvalidOperationException("Could not find your character, so there is no spot for the network test.");

            var origin = player.Pos3D;
            var heading = player.Heading;
            var forward = UnitVector(heading);
            var start = new Vector3(new Vector2(origin.X, origin.Y) + forward * 5, origin.Z);
            var target = new Vector3(new Vector2(start.X, start.Y) + forward * 8, origin.Z);
            var moveHeading = heading + 45f.Deg();
            var spec = new NetworkNpcSpawnSpec
            {
                BNpcBaseId = 4909,
                BNpcNameId = 3765,
                Level = 90,
                Pos = start,
                Heading = heading
            };
            var requestedAt = run.Scheduler.ElapsedSeconds;

            run.Entities.SpawnNetworkBNpc(spec, actor =>
            {
                run.Actors.Add(actor);
                CheckNetworkEntityTables(run, actor);
                CheckEntityTest(run, Vector3.Distance(actor.Pos3D, start) < 0.15f, "Spawn position from the packet works");
                LogEntityTest(run, FormattableString.Invariant($"Network character {actor.Id:X8} was ready after {run.Scheduler.ElapsedSeconds - requestedAt:0.000} s in object slot {actor.Entity.Identity.Slot}. Check its model, name and that you can target it."));

                WaitForNetworkTargetability(run, actor, true, () =>
                {
                    CheckEntityTest(run, true, "Network character is targetable by default (flag and game check are both true)");
                    actor.Entity.SetTargetable(false);

                    WaitForNetworkTargetability(run, actor, false, () =>
                    {
                        CheckEntityTest(run, true, "ActorControl turned targeting off");
                        actor.Entity.SetTargetable(true);

                        WaitForNetworkTargetability(run, actor, true, () =>
                        {
                            CheckEntityTest(run, true, "ActorControl turned targeting on");
                            BeginNetworkMovementTest(run, actor, spec, target, moveHeading, castTime);
                        });
                    });
                });
            });
        }

        private void BeginNetworkMovementTest(EntityBehaviorRun run, SimActor actor, NetworkNpcSpawnSpec spec,
            Vector3 target, float moveHeading, float castTime)
        {
            // 此段只发送移动包，不运行 SimActor.MoveTo 或直接写位置。
            actor.Entity.ActorMove(target, moveHeading, 40);
            var moveStartedAt = run.Scheduler.ElapsedSeconds;
            LogEntityTest(run, "ActorMove sent: 8 units forward, turn 45 degrees, speed value 40 (about 4 units per second). Watch how the game moves it. It faces a different way than it moves on purpose.");

            WaitForNetworkMove(run, actor, target, moveStartedAt + 6, () =>
            {
                CheckEntityTest(run, actor.Entity.IsTargetable, "Still targetable after moving");
                CheckEntityTest(run, AngleBetween(actor.Heading, moveHeading) < 0.02, "ActorMove facing works");
                LogEntityTest(run, FormattableString.Invariant($"ActorMove arrived after {run.Scheduler.ElapsedSeconds - moveStartedAt:0.000} s. Next is a cast with a tell delay of 0.5 s."));
                actor.CastUntargeted(new ActionDef(EntityTestActionId) { OmenDelay = 0.5f });
                CheckEntityTest(run, actor.Entity.CastingActionId == EntityTestActionId, "The game's ActorCast started the cast");

                run.Scheduler.ScheduleAfter(castTime + 0.5, () =>
                {
                    CheckEntityTest(run, actor.Entity.CastingActionId == 0 && actor.Entity.IsTargetable,
                        "Network character finished its cast and is still targetable");
                    var oldId = actor.Id;
                    var slot = actor.Entity.Identity.Slot;
                    run.Entities.Delete(actor);
                    CheckEntityTest(run, !actor.IsActive && !actor.Entity.IsAlive &&
                        CharacterManager.Instance().GetBattleCharaPtr(slot / 2) == IntPtr.Zero &&
                        GameObjectManager.Instance().Objects.IndexSorted[slot].IsNull(),
                        "Despawn cleared the battle list and object table, old references no longer work");

                    run.Entities.SpawnNetworkBNpc(spec, next =>
                    {
                        run.Actors.Add(next);
                        CheckNetworkEntityTables(run, next);
                        CheckEntityTest(run, next.Id != oldId, "A new spawn gets a new entity ID");

                        WaitForNetworkTargetability(run, next, true, () =>
                        {
                            CheckEntityTest(run, true, "The new character is targetable by default");
                            next.Entity.ActorMove(target, spec.Heading, 20);
                            LogEntityTest(run, "Spawned again and movement sent. Everything stops and gets removed in half a second. You can also start the test and stop it right away, to check that a waiting spawn can be cancelled.");
                            run.Scheduler.ScheduleAfter(0.5, () => StopEntityBehaviorTest(run, "Network test done"), "Stop the network entity test");
                        });
                    });
                }, "Remove and spawn the network character again");
            });
        }

        private void WaitForNetworkTargetability(EntityBehaviorRun run, SimActor actor, bool expected, Action ready)
        {
            // 登记早于模型加载完成；只轮询检查，不反复发送控制包掩盖后续状态覆盖。
            var deadline = run.Scheduler.ElapsedSeconds + 3;
            Action poll = null;

            poll = () =>
            {
                var flags = (ObjectTargetableFlags)actor.Entity.Native.TargetableStatus;
                var flag = (flags & ObjectTargetableFlags.IsTargetable) != 0;
                var targetable = actor.Entity.IsTargetable;
                var detail = $"entity {actor.Id:X8}, targetable flag 0x{(byte)flags:X2}, game check: {(targetable ? "targetable" : "not targetable")}";

                if (flag == expected && targetable == expected)
                {
                    LogEntityTest(run, detail);
                    ready();
                }
                else if (run.Scheduler.ElapsedSeconds >= deadline)
                    throw new TimeoutException($"Timeout while waiting for targeting to turn {(expected ? "On" : "Off")}: {detail}.");
                else
                    run.Scheduler.ScheduleAfter(0.05, poll, "Wait until the network character is targetable");
            };

            run.Scheduler.ScheduleAfter(0.05, poll, "Wait until the network character is targetable");
        }

        private void CheckNetworkEntityTables(EntityBehaviorRun run, SimActor actor)
        {
            var slot = actor.Entity.Identity.Slot;
            CheckEntityTest(run, slot >= 2 && slot < 200 && slot % 2 == 0 &&
                CharacterManager.Instance().GetBattleCharaPtr(slot / 2) == actor.Entity.Address &&
                GameObjectManager.Instance().Objects.IndexSorted[slot].Ptr == actor.Entity.Address,
                "The character is in the battle list and both object tables point to the same entity");
        }

        private void WaitForNetworkMove(EntityBehaviorRun run, SimActor actor, Vector3 target, double deadline, Action arrived)
        {
            run.Scheduler.ScheduleAfter(0.05, () =>
            {
                if (!actor.IsActive)
                    throw new InvalidOperationException("The character disappeared during its network movement.");

                if (Vector3.Distance(actor.Pos3D, target) < 0.15f)
                {
                    CheckEntityTest(run, true, "ActorMove reached the target without writing the position directly (small rounding errors are fine)");
                    arrived();
                }
                else if (run.Scheduler.ElapsedSeconds >= deadline)
                    throw new TimeoutException(FormattableString.Invariant($"ActorMove did not reach the target. Position {actor.Pos3D}, target {target}."));
                else
                    WaitForNetworkMove(run, actor, target, deadline, arrived);
            }, "Wait for the game to handle the movement packet");
        }
    }
}
