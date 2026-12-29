using Simulant.Content.U6b.ActionDefs;
using Simulant.Content.U6b.EntityDefs;
using Simulant.Content.U6b.Mechanics;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Simulation;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static Simulant.Content.U6b.Scene;
using static Simulant.Utils.Maths;
using Monitor = Simulant.Content.U6b.Presets.P32屏幕探测.Monitor;

namespace Simulant.Content.U6b.Presets
{
    /// <summary>潜能量欧米茄。两轮男女分身和扩散波动炮后，三传处理屏幕，四传接线拉开冲击波。</summary>
    [PhaseSelectionOrder(5.3)]
    internal sealed partial class P53三运 : P5DynamisPresetBase
    {
        internal enum World
        {
            Random, Far1, Near1, Far2, Near2, None
        }

        internal enum Wave
        {
            [RandomEnum(FrontBack, Sides)]
            Random, FrontBack, Sides
        }

        public override string Name => "P5-3 Omega";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 12, 29);
        public override string Description =>
            "LPDU. Dodge as one group on a cardinal: Omega-M's side, only blades with sword is on Omega-F's side. Staff and sword is far out, staff and shield in the middle, blades close in.\n" +
            "Then marks: Bind 1 and 2 take the screen, later the tethers. Attack 1 and 4 are for Distant World, Attack 2 and 3 for Near World.";

        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            Choice(nameof(SelfWorld), "Your Near / Distant World", World.Random,
                (World.Random, "Random"),
                (World.Far1, "Distant World, first"),
                (World.Near1, "Near World, first"),
                (World.Far2, "Distant World, second"),
                (World.Near2, "Near World, second"),
                (World.None, "No marker")),
            Choice(nameof(FirstWave), "Diffuse Wave Cannon", Wave.Random,
                (Wave.Random, "Random"),
                (Wave.FrontBack, "Front / back, then sides"),
                (Wave.Sides, "Sides, then front / back")),
            new CheckBoxOption(nameof(HidePartyDuringCombo), "Hide party in M/F combo", false,
                "Hides the other seven from the first clones until the second Diffuse Wave Cannon. The full P5 uses this setting too."),
            Choice(nameof(BossMonitor), "Boss screen", Monitor.Either,
                (Monitor.Either, "Random"),
                (Monitor.Left, "Left screen"),
                (Monitor.Right, "Right screen"))
        };

        internal World SelfWorld { get; set; }
        internal Wave FirstWave { get; set; }
        internal bool HidePartyDuringCombo { get; set; }
        internal Monitor BossMonitor { get; set; }

        protected override int Operation => 3;
        protected override double EndAt => 65;
        // 三传两发远近世界后，屏幕侧最多覆盖八人。
        protected override int HelperCount => 10;

        private SimActor _body;
        private SimActor _beetle;
        private int _beetleDir4;
        private readonly SimActor[] _men = new SimActor[2];
        private readonly SimActor[] _women = new SimActor[2];
        private readonly int[] _maleDirN4 = new int[2];
        private (bool Shield, bool Sword)[] _forms;

        protected override void LoadSubPresetOptions(PresetConfiguration options)
        {
            HidePartyDuringCombo = options.Read(nameof(HidePartyDuringCombo), false);
            SelfWorld = World.Random;
            FirstWave = Wave.Random.ResolveRandom(Random);
            BossMonitor = Monitor.Either.ResolveRandom(Random);
        }

        internal override SimTimeline BuildMechanic()
        {
            const double firstPairAt = 10.15;
            const double comboEnd = 27.8;
            var timeline = base.BuildMechanic();
            timeline.At(0, SpawnClones, "Omega and both M/F pairs in place");
            timeline.At(0, () => Scene.OmegaM.FollowTopEnmity = EnmityFollowMode.FacingOnly, "Omega-F faces top aggro after the cast");
            timeline.Repeat(5.55, 3.02, 9, _ => AutoAttackTwin(Scene.OmegaM, Actions.AutoAttack_P5F), "Omega-F auto-attack");
            timeline.At(8, Transform, "M/F clones transform");
            timeline.At(8, MarkWorlds, "Both sets of Near / Distant World");
            if (HidePartyDuringCombo)
            {
                timeline.At(firstPairAt, () => SetPartyHidden(true), "M/F combo hides the party");
                timeline.At(comboEnd, () => SetPartyHidden(false), "M/F combo ends, party visible again");
            }
            timeline.At(firstPairAt, () => _body.PlayTimeline(7747), "Omega body appears");
            timeline.At(firstPairAt, () => RevealPair(0), "First M/F pair appears");
            timeline.At(14.15, () => RevealPair(1), "Second M/F pair appears");
            timeline.At(14.35, StartWaves, "Diffuse Wave Cannon cast");
            timeline.At(21.8, () => CastPair(0), "First M/F pair cast");
            timeline.At(22.45, () => CastCones(0), "Diffuse Wave Cannon 1");
            timeline.At(23.6, () => MoveAll(SafeSpot(1), 26.5, comboEnd, urgent: true), "To the second safe spot");
            timeline.At(25.8, () => CastPair(1), "Second M/F pair cast");
            timeline.At(26.4, SecondWave, "Boss fires the other way");
            timeline.At(26.5, () => CastCones(1), "Diffuse Wave Cannon 2");
            timeline.At(30.3, HideBoss, "Omega-F untargetable");
            timeline.At(30.5, HideClones, "Omega-F and the clones vanish");
            timeline.At(32.8, DespawnClones, "Remove the clones");

            AddWorlds(timeline);
            timeline.At(58.2, () => Scene.OmegaM.ActorSetPos(new Vector3(Center, 0), πf), "Omega-F returns to the middle");
            timeline.At(58.3, () => Scene.OmegaM.PlayTimeline(7747), "Omega-F appears");
            timeline.At(60.5, () => MoveAll(SimPosition.Ellipse(Center, 6), (62, 64.5), 65), "Everyone back to the middle");
            timeline.At(62.35, ReturnBoss, "Omega-F targetable");
            return timeline;
        }

        /// <summary>只切换假队友的可见性，保留两轮走位、受击判定和三传头标。</summary>
        private void SetPartyHidden(bool hidden)
        {
            foreach (var slot in AllSlots)
                if (slot != Self)
                    Scene.Party[slot].ActorControl(ActorControlCategory.SetObjectVisibility, hidden ? 1u : 0u);
        }

        private void SpawnClones()
        {
            // 两名 M 占相邻斜点，各自与一名 F 隔场相对。两轮从四种变形组合中抽取不同的两种。
            _maleDirN4[0] = Random.Next(4);
            _maleDirN4[1] = (_maleDirN4[0] + (Random.Next(2) == 0 ? 1 : 3)) % 4;
            _forms = Random.Shuffled((true, true), (true, false), (false, true), (false, false));
            _beetleDir4 = Random.Next(4);
            Scene.EntityManager.SpawnNetworkBNpc(Npcs.欧米茄本体.At(Center, πf), actor => _body = actor);
            for (var i = 0; i < 2; i++)
            {
                var round = i;
                var heading = _maleDirN4[i].DirToRad(-4);
                var offset = Polar(10, heading);
                var male = Npcs.欧米茄M分身.At(Center + offset, (float)NormalizeRad(heading + π));
                var female = Npcs.欧米茄F分身.At(Center - offset, (float)heading);
                Scene.EntityManager.SpawnNetworkBNpc(male, actor => _men[round] = actor);
                Scene.EntityManager.SpawnNetworkBNpc(female, actor => _women[round] = actor);
            }

            var beetle = Npcs.欧米茄分身.At(Center + PolarDir(20, _beetleDir4, 4), (float)(_beetleDir4 + 2).DirToRad(4));
            Scene.EntityManager.SpawnNetworkBNpc(beetle, actor => _beetle = actor);
        }

        private void Transform()
        {
            for (var i = 0; i < 2; i++)
            {
                if (_forms[i].Shield)
                    OmegaMF.DrawWeapon(_men[i]);
                if (_forms[i].Sword)
                    OmegaMF.DrawWeapon(_women[i]);
            }
        }

        private void RevealPair(int round)
        {
            _men[round].PlayTimeline(7747);
            _women[round].PlayTimeline(7747);
        }

        private void StartWaves()
        {
            _body.Cast(FirstWave == Wave.FrontBack ? Actions.扩散波动炮_先前后 : Actions.扩散波动炮_先左右);
            MoveAll(SafeSpot(0), (17.5, 22), 23.6);
        }

        private void SecondWave()
            => _body.Execute(FirstWave == Wave.FrontBack ? Actions.扩散波动炮_后左右 : Actions.扩散波动炮_后前后);

        private void CastPair(int round)
        {
            var (shield, sword) = _forms[round];
            var name = $"Clones {round + 1} / ";
            OmegaMF.WeaponCastM(this, _men[round], shield, name);
            OmegaMF.WeaponCastF(this, _women[round], sword, name);
        }

        private bool FrontBack(int round) => (FirstWave == Wave.FrontBack) == (round == 0);

        /// <summary>本体负责读条和演出，实际伤害由场中两个朝向相反的扇形分别判定。</summary>
        private void CastCones(int round)
        {
            var frontBack = FrontBack(round);
            var name = $"Diffuse Wave Cannon {round + 1}" + (frontBack ? " (front / back)" : " (sides)");
            var dir4 = frontBack ? 0 : 1;
            for (var i = 0; i < 2; i++)
            {
                var heading = (float)(dir4 + i * 2).DirToRad(4);
                Scene.NextDummy(Center, heading).Cast(Actions.扩散波动炮_实际扇形, heading: heading)
                    .OnHit(hit => CheckDamageDown(name, hit));
            }
        }

        /// <summary>
        /// LPDU: always one of the two cardinals beside Omega-M, except for blades with sword, then beside Omega-F.
        /// Of these two the one Diffuse Wave Cannon does not hit.
        /// </summary>
        private SimPosition SafeSpot(int round)
        {
            var (shield, blades) = _forms[round];
            var male = Polar(1, _maleDirN4[round].DirToRad(-4));
            var cardinal = FrontBack(round) ? new Vector2(Math.Sign(male.X), 0) : new Vector2(0, Math.Sign(male.Y));
            if (blades)
                return SimPosition.Ellipse(Center + cardinal * (shield ? 4.2f : -4.2f), 0.55f);
            return SimPosition.Ellipse(Center + cardinal * (shield ? 9.6f : 16.7f), 0.8f);
        }

        private void HideBoss()
        {
            Scene.OmegaM.FollowTopEnmity = EnmityFollowMode.Disabled;
            Scene.OmegaM.SetTargetable(false);
        }

        private void HideClones()
        {
            Scene.OmegaM.PlayTimeline(7737);
            foreach (var clone in _men.Concat(_women))
                clone.PlayTimeline(7737);
        }

        private void DespawnClones()
        {
            foreach (var clone in _men.Concat(_women))
                clone.Despawn();
        }

        private void ReturnBoss()
        {
            Scene.OmegaM.SetTargetable(true);
            Scene.OmegaM.FollowTopEnmity = EnmityFollowMode.FacingOnly;
        }
    }
}
