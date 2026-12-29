using Simulant.Core.Entity;
using Simulant.Game;
using Simulant.Game.FFCS.Client.Game;
using Simulant.Game.FFCS.Client.Game.Character;
using Simulant.Game.FFCS.Client.Game.Group;
using Simulant.Game.FFCS.Client.Network;
using Simulant.Simulation.Runtime;
using System;
using System.Numerics;
using static Simulant.Utils.Maths;

namespace Simulant
{
    internal partial class Test
    {
        private const ushort PartyTestRegen = 158;
        private const ushort PartyTestWeakness = 43;

        private void BeginPartyTest(EntityBehaviorRun run)
        {
            EnsureEntityTestReady();
            var source = _host.EntityProvider.GetMyself();

            if (source == null || !source.IsAlive)
                throw new InvalidOperationException("Could not find your character, so the test party cannot be made.");

            var origin = source.Pos3D;
            var heading = source.Heading;
            var forward = UnitVector(heading);
            var right = forward.RotateDir(-1, 4);
            var members = new SimActor[8];
            members[0] = run.Entities.Attach(source);
            var jobs = new[]
            {
                Job.PLD,
                Job.WHM,
                Job.SCH,
                Job.MNK,
                Job.DRG,
                Job.BRD,
                Job.BLM
            };
            var names = new[]
            {
                "Test Paladin",
                "Test White Mage",
                "Test Scholar",
                "Test Monk",
                "Test Dragoon",
                "Test Bard",
                "Test Black Mage"
            };
            SimActor boss = null;
            var readyCount = 0;
            Action ready = () =>
            {
                if (++readyCount != 8)
                    return;

                run.Entities.Party.AddRange(members);
                run.Entities.ShowParty(_host.PartyService);
                WaitForPartyTestRoster(run, members, boss, run.Scheduler.ElapsedSeconds + 5);
            };

            for (var i = 0; i < jobs.Length; i++)
            {
                var index = i + 1;
                var position = new Vector2(origin.X, origin.Y) + forward * 5 + right * ((i - 3) * 3);

                run.Entities.SpawnNetworkPlayer(new NetworkPlayerSpawnSpec
                {
                    Job = jobs[i],
                    Name = names[i],
                    AppearanceSource = source,
                    Pos = new Vector3(position, origin.Z),
                    Heading = heading,
                    MaxHp = 10000,
                    Hp = 10000
                }, actor =>
                {
                    members[index] = actor;
                    run.Actors.Add(actor);
                    CheckNetworkEntityTables(run, actor);
                    ready();
                });
            }

            run.Entities.SpawnNetworkBNpc(new NetworkNpcSpawnSpec
            {
                BNpcBaseId = 4909,
                BNpcNameId = 3765,
                Level = 90,
                Pos = new Vector3(new Vector2(origin.X, origin.Y) + forward * 12, origin.Z),
                Heading = heading
            }, actor =>
            {
                boss = actor;
                run.Actors.Add(actor);
                CheckNetworkEntityTables(run, actor);
                ready();
            });
        }

        private void WaitForPartyTestRoster(EntityBehaviorRun run, SimActor[] members, SimActor boss, double deadline)
        {
            run.Scheduler.ScheduleAfter(0.1, () =>
            {
                var group = GroupManager.Instance().ThrowIfNull().MainGroup;
                var matches = group.MemberCount.Get() == members.Length;

                for (var i = 0; matches && i < members.Length; i++)
                    matches = group.GetPartyMember(i).EntityId.Get() == members[i].Id;

                if (matches)
                {
                    CheckEntityTest(run, true, "The party list has eight members with the right IDs in the right order");
                    BeginPartyTestObservation(run, members, boss);
                }
                else if (run.Scheduler.ElapsedSeconds >= deadline)
                    throw new TimeoutException("The party list did not show the eight test members within five seconds.");
                else
                    WaitForPartyTestRoster(run, members, boss, deadline);
            }, "Wait for the party list to update");
        }

        private void BeginPartyTestObservation(EntityBehaviorRun run, SimActor[] members, SimActor boss)
        {
            // 只操作本次生成的两名玩家；索引 0 是借用的自身，不修改其血量或状态。
            var first = members[1];
            var second = members[2];
            boss.Entity.ActorControl(ActorControlCategory.SetBattle, 1);
            SetPartyTestBossTarget(boss, first);
            run.Entities.SetPartyEnmity(boss, 5, 100, 90, 70, 60, 50, 40, 30);
            LogEntityTest(run, $"The party of eight is ready, you have 30 seconds to look. Target the NPC in front of you ({boss.Id:X8}) to check aggro: Test Paladin first, Test White Mage second. You enter combat for the test and go back to normal at the end. Your own HP and statuses do not change.");

            run.Scheduler.ScheduleAfter(5, () =>
            {
                first.Entity.SetNetworkVitals(2500);
                second.Entity.SetNetworkVitals(5000);
                first.SetStatus(PartyTestRegen, 30, source: first);
                second.SetStatus(PartyTestWeakness, 30, source: second);
                LogEntityTest(run, "Step 1: Test Paladin drops to 25% HP and gets Regen, Test White Mage drops to 50% HP and gets Weakness. Check the HP bars and status icons in the party list.");
                CheckPartyTestVitals(run, first, second, 2500, 5000, PartyTestRegen, PartyTestWeakness,
                    "First HP and statuses set on the bots");
            }, "Party test: lower HP and add statuses");

            run.Scheduler.ScheduleAfter(15, () =>
            {
                first.Entity.SetNetworkVitals(7500);
                second.Entity.SetNetworkVitals(2000);
                first.RemoveStatus(PartyTestRegen);
                second.RemoveStatus(PartyTestWeakness);
                second.SetStatus(PartyTestRegen, 30, source: second);
                SetPartyTestBossTarget(boss, second);
                run.Entities.SetPartyEnmity(boss, 10, 40, 100, 90, 80, 70, 60, 50);
                LogEntityTest(run, "Step 2: Test Paladin goes to 75% HP without statuses, Test White Mage goes to 20% HP with Regen. Aggro is now 100 for Test White Mage and 40 for Test Paladin.");
                CheckPartyTestVitals(run, first, second, 7500, 2000, 0, PartyTestRegen,
                    "Second HP and statuses set on the bots");
            }, "Party test: update HP, statuses and aggro");

            run.Scheduler.ScheduleAfter(23, () =>
            {
                first.Entity.SetNetworkVitals(first.Entity.MaxHp);
                second.Entity.SetNetworkVitals(second.Entity.MaxHp);
                second.RemoveStatus(PartyTestRegen);
                LogEntityTest(run, "Step 3: both test players are back to full HP and lose the test statuses. After 30 seconds your real party comes back and the test characters are removed.");
                CheckPartyTestVitals(run, first, second, 10000, 10000, 0, 0,
                    "Bots are back to full HP without test statuses");
            }, "Party test: bots back to normal");

            run.Scheduler.ScheduleAfter(30, () => StopEntityBehaviorTest(run, "Party list test done"),
                "Restore the real party and end the party list test");
        }

        private static void SetPartyTestBossTarget(SimActor boss, SimActor target)
            => PacketDispatcher.HandleActorControl(boss.Id, ActorControlCategory.SetTarget, 0, 0, 0, 0, 0, 0, 0, 0, target.Id, 0);

        private void CheckPartyTestVitals(EntityBehaviorRun run, SimActor first, SimActor second,
            uint firstHp, uint secondHp, ushort firstStatus, ushort secondStatus, string description)
        {
            CheckEntityTest(run, first.Entity.Hp == firstHp && second.Entity.Hp == secondHp &&
                PartyTestStatusMatches(first.Entity.Native.StatusManager, firstStatus) &&
                PartyTestStatusMatches(second.Entity.Native.StatusManager, secondStatus), description);
            var group = GroupManager.Instance().MainGroup;
            var a = group.GetPartyMember(1);
            var b = group.GetPartyMember(2);
            CheckEntityTest(run, a.EntityId.Get() == first.Id && b.EntityId.Get() == second.Id &&
                a.CurrentHP.Get() == firstHp && b.CurrentHP.Get() == secondHp,
                $"HP in the party list is right (Paladin {a.CurrentHP.Get()}, White Mage {b.CurrentHP.Get()})");
            LogEntityTest(run, "HP of the characters and the party list was checked. Now look at the HP bars, statuses and aggro in the party list yourself.");
        }

        private static bool PartyTestStatusMatches(StatusManager statuses, ushort expectedStatus)
        {
            var bytes = statuses.Ptr.ReadBytes(PartyMember.StatusCount * 0x10, 0x8);
            var found = expectedStatus == 0;

            for (var i = 0; i < PartyMember.StatusCount; i++)
            {
                var statusId = BitConverter.ToUInt16(bytes, i * 0x10);

                if (statusId == expectedStatus)
                    found = true;

                if ((statusId == PartyTestRegen || statusId == PartyTestWeakness) && statusId != expectedStatus)
                    return false;
            }

            return found;
        }
    }
}
