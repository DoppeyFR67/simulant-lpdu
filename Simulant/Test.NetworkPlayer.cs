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
        private void BeginNetworkPlayerTest(EntityBehaviorRun run)
        {
            EnsureEntityTestReady();
            var source = _host.EntityProvider.GetMyself();

            if (source == null || !source.IsAlive)
                throw new InvalidOperationException("Could not find your character, so its look cannot be copied.");

            var origin = source.Pos3D;
            var heading = source.Heading;
            var forward = UnitVector(heading);
            var right = forward.RotateDir(-1, 4);
            var jobs = new[]
            {
                Job.PLD,
                Job.WHM,
                Job.PCT
            };
            var names = new[]
            {
                "Sim Paladin",
                "Sim White Mage",
                "Sim Pictomancer"
            };
            var actors = new SimActor[jobs.Length];
            var readyCount = 0;

            for (var i = 0; i < jobs.Length; i++)
            {
                var index = i;
                var start = new Vector2(origin.X, origin.Y) + forward * 5 + right * ((i - 1) * 5);
                var spec = new NetworkPlayerSpawnSpec
                {
                    Job = jobs[i],
                    Name = names[i],
                    Pos = new Vector3(start, origin.Z),
                    Heading = heading,
                    AppearanceSource = source
                };

                run.Entities.SpawnNetworkPlayer(spec, actor =>
                {
                    actors[index] = actor;
                    run.Actors.Add(actor);
                    CheckNetworkEntityTables(run, actor);
                    CheckEntityTest(run, actor.Entity.ObjectKind == ObjectKind.Pc && actor.Entity.Job == spec.Job,
                        $"{spec.Name}: character type and job are right");
                    CheckEntityTest(run, Vector3.Distance(actor.Pos3D, spec.Pos) < 0.15f,
                        $"{spec.Name}: spawn position is right");
                    LogEntityTest(run, $"{spec.Name}: entity {actor.Id:X8}, network slot {actor.Entity.Identity.Slot / 2}; " +
                        (JobEquipment.Sets.ContainsKey(spec.Job) ? "uses the Phantom weapon and the level 99 job gear, look copied from you." : "no gear set for this job, keeps your gear and look."));

                    WaitForNetworkTargetability(run, actor, true, () =>
                    {
                        CheckEntityTest(run, true, $"{spec.Name} appeared and is targetable");

                        if (++readyCount != actors.Length)
                            return;

                        LogEntityTest(run, "Three bots are ready. They stay for four seconds so you can check look, gear, dyes and names, then they all move forward.");
                        run.Scheduler.ScheduleAfter(4, () => MoveNetworkPlayers(run, actors, forward, heading), "Move network bots");
                    });
                });
            }
        }

        private void MoveNetworkPlayers(EntityBehaviorRun run, SimActor[] actors, Vector2 forward, float heading)
        {
            var arrivedCount = 0;

            foreach (var actor in actors)
            {
                var position = actor.Pos3D;
                var target = new Vector3(new Vector2(position.X, position.Y) + forward * 6, position.Z);
                actor.Entity.ActorMove(target, heading, 30);

                WaitForNetworkMove(run, actor, target, run.Scheduler.ElapsedSeconds + 6, () =>
                {
                    CheckEntityTest(run, actor.Entity.IsTargetable, $"Bot {actor.Id:X8} is still targetable after moving");

                    if (++arrivedCount != actors.Length)
                        return;

                    LogEntityTest(run, "All three bots arrived. In two seconds the network slots are checked and the test ends.");

                    run.Scheduler.ScheduleAfter(2, () =>
                    {
                        foreach (var current in actors)
                        {
                            var slot = current.Entity.Identity.Slot;
                            run.Entities.Delete(current);
                            CheckEntityTest(run, !current.IsActive && !current.Entity.IsAlive &&
                                CharacterManager.Instance().GetBattleCharaPtr(slot / 2) == IntPtr.Zero &&
                                GameObjectManager.Instance().Objects.IndexSorted[slot].IsNull(),
                                $"Bot {current.Id:X8} removed, its network slot is empty");
                        }

                        StopEntityBehaviorTest(run, "Network player test done");
                    }, "Remove network bots");
                });
            }
        }
    }
}
