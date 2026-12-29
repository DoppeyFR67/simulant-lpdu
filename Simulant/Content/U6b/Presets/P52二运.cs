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
    /// <summary>从西格玛潜能量起读到欧米茄 F 回场，依次处理故障、波动炮、击退踩塔与第二次远近世界。</summary>
    [PhaseSelectionOrder(5.2)]
    internal sealed partial class P52二运 : P5DynamisPresetBase
    {
        internal enum TailDirection
        {
            [RandomEnum(Clockwise, Counterclockwise)]
            Random,
            Clockwise,
            Counterclockwise
        }

        internal enum SpreadStrat
        {
            Lpdu,
            Tilted,
            Straight
        }

        public override string Name => "P5-2 Sigma";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 12, 29);
        public override string Description =>
            "LPDU: Waymark Towers. Start in two columns, healer, ranged, melee, tank from front to back: H1 R1 M1 T1 left, H2 R2 M2 T2 right. Same symbol as somebody in your column? The one further back crosses over.\n" +
            "Then line up in front of Omega-M by symbol: cross, square, circle, triangle. Spread to your waymark (in front of it for mid, at the wall for far) and remember it, it tells you your tower.\n" +
            "The CN spreads go by head markers. There, with Far glitch, your partner may stand too close on purpose, so hug the wall.";
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            Choice(nameof(Strat), "Strat", SpreadStrat.Lpdu,
                (SpreadStrat.Lpdu, "LPDU: Waymark Towers"),
                (SpreadStrat.Tilted, "CN: tilted spread (22.5°)"),
                (SpreadStrat.Straight, "CN: straight spread")),
            Choice(nameof(Priority), "Line-up order", PrioTMRH,
                "Only for LPDU. Who stands in which column. When both of a pair have a Wave Cannon marker, the left one takes north or west.",
                (PrioTMRH, "LPDU: H1 R1 M1 T1 left, H2 R2 M2 T2 right"),
                (PrioLpduSynergy, "Same sides as in P2: T1 H1 M1 R1 | R2 M2 H2 T2"),
                (PrioHTDH, "H1 T1 T2 M1 M2 R1 R2 H2"),
                (PrioTHD, "T1 T2 H1 H2 M1 M2 R1 R2")),
            Choice(nameof(SelfNumber), "Your marker", TargetNumber.Random,
                "LPDU has no numbers, choose your Wave Cannon marker.\nCN: 1 to 3 get Attack or Bind with that number at random. The fourth pair gets Attack 4 or Square when tilted, Ignore 1 or 2 when straight.",
                (TargetNumber.Random, "Random"),
                (TargetNumber.First, "None (CN: number 1)"),
                (TargetNumber.Second, "You and your partner, west or east (CN: number 2)"),
                (TargetNumber.Third, "Only you (CN: number 3)"),
                (TargetNumber.Fourth, "You and your partner, north or south (CN: 4 / Ignore)")),
            GlitchLinkDistanceOption(),
            WeaponTypeOptionF(),
            Choice(nameof(Turn), "Rear Lasers", TailDirection.Random,
                (TailDirection.Random, "Random"), (TailDirection.Clockwise, "Clockwise"), (TailDirection.Counterclockwise, "Counterclockwise"))
        };

        internal SpreadStrat Strat { get; set; }
        private bool Lpdu => Strat == SpreadStrat.Lpdu;
        private bool Diagonal => Strat == SpreadStrat.Tilted;
        internal TailDirection Turn { get; set; }
        protected override int Operation => 2;
        protected override double EndAt => 70;
        protected override int HelperCount => 12;

        private bool Clockwise => Turn == TailDirection.Clockwise;
        private int _maleDir8;
        private int _femaleDir8;
        private double MaleNorth => _maleDir8.Dir8ToRad();
        private double FemaleNorth => _femaleDir8.Dir8ToRad();
        private SimActor _clone;
        private SimActor _body;
        private SimActor _tail;
        private readonly SimActor[] _arms = new SimActor[2];
        private int _nearWorld;
        private int _farWorld;

        /// <summary>一运结束时有六人各一层潜能量。完整阶段沿用实际层数。</summary>
        protected override void SeedEnergy()
        {
            foreach (var slot in Random.Shuffled(AllSlots).Take(6))
                SetEnergy(slot, 1);
        }

        /// <summary>完整阶段沿用分散解法，开场头标、故障、女刀和激光方向均随机。</summary>
        protected override void LoadSubPresetOptions(PresetConfiguration options)
        {
            Strat = options.Read(nameof(Strat), SpreadStrat.Lpdu);
            Priority = options.Read(nameof(Priority), PrioTMRH);
            SelfNumber = TargetNumber.Random;
            LinkDistance = Glitch.Random.ResolveRandom(Random);
            WeaponF = WeaponTypeF.Random.ResolveRandom(Random);
            Turn = TailDirection.Random.ResolveRandom(Random);
        }

        /// <summary>所有时刻从 8014 起读算起。前半以 M 为北，后半重新抽取 F 的方位。</summary>
        internal override SimTimeline BuildMechanic()
        {
            var timeline = base.BuildMechanic();
            _maleDir8 = Random.Next(8);
            _femaleDir8 = Random.Next(8);
            var worlds = Random.Shuffled(AllSlots);
            _nearWorld = worlds[0];
            _farWorld = worlds[1];
            DrawPairs();

            timeline.At(0.35, SpawnParts, "Spawn Omega, clone and parts");
            timeline.At(8, () => 远近世界.Mark(this, _nearWorld, _farWorld, 56), "Sigma Near / Distant World");
            BuildTransformation(timeline);
            BuildSpread(timeline);
            BuildTowers(timeline);
            BuildSecondWorld(timeline);
            return timeline;
        }

        /// <summary>分身先于 M 出现在其对侧，场中的本体朝向分身。两只右臂在分散和二传时重复使用。</summary>
        private void SpawnParts()
        {
            var manager = Scene.EntityManager;
            var opposite = (float)NormalizeRad(MaleNorth + π);
            manager.SpawnNetworkBNpc(Npcs.欧米茄分身.At(Center + Polar(20, opposite), (float)MaleNorth), actor => _clone = actor);
            manager.SpawnNetworkBNpc(Npcs.欧米茄本体.At(Center, opposite), actor => _body = actor);
            manager.SpawnNetworkBNpc(Npcs.右臂.At(Center, πf), actor => _arms[0] = actor);
            manager.SpawnNetworkBNpc(Npcs.右臂.At(Center, πf), actor => _arms[1] = actor);
            manager.SpawnNetworkBNpc(Npcs.尾部组.At(Center, πf), actor => _tail = actor);
        }

        /// <summary>同一首领由 M 经液态变成 F。变形演出在场边，击退前返回场中。</summary>
        private void BuildTransformation(SimTimeline timeline)
        {
            var boss = Scene.OmegaM;
            var inward = (float)NormalizeRad(MaleNorth + π);
            timeline.At(8, Leave, "Omega-M leaves");
            timeline.At(10.15, ShowMale, "Omega-M appears at the edge");
            timeline.At(13.1, () => _body.PlayTimeline(7747), "Middle Omega appears");
            timeline.At(16.1, () => _clone.PlayTimeline(7747), "Omega clone appears");
            timeline.At(22.35, () => boss.Execute(Actions.变形F), "Turns into F");
            timeline.At(23.35, () => Scene.NextDummy(boss.Pos, inward).Execute(Actions.变形演出1), "Liquid effect");
            timeline.At(23.4, () => OmegaMF.Liquid(boss, true, p2: false), "Omega turns liquid");
            timeline.At(24.45, () => boss.Execute(Actions.变形演出2), "Liquid motion");
            timeline.At(24.95, () => boss.SetModelState(11), "Liquid idle");
            timeline.At(26.9, () => _clone.PlayTimeline(7737), "Omega clone leaves");
            timeline.At(28.55, () => boss.Execute(Actions.西格玛液态变形), "Liquid becomes Omega-F");
            timeline.At(29.45, () => _body.PlayTimeline(7737), "Omega leaves");
            timeline.At(31.85, () => _body.Despawn(), "Remove the Omega body");
            timeline.At(32.15, () => Scene.NextDummy(boss.Pos, inward).Execute(Actions.变形演出3), "Omega-F transform effect");
            timeline.At(32.25, () => OmegaMF.Restore(boss, false, p2: false), "Switch to Omega-F form");
            timeline.At(32.75, () => boss.Execute(Actions.变形演出4), "Omega-F transform motion");
            timeline.At(33.35, () => boss.SetModelState(11), "Omega-F idle");
            timeline.At(34.8, () => boss.ExecuteAt(Actions.双子归位F, new Vector3(Center, 0), inward, hits: new[] { boss }), "Omega-F jumps to the middle");
            timeline.At(35.55, () => boss.ActorMove(new Vector3(Center, 0), inward, 0), "Omega-F to the middle");
            timeline.At(39.05, () => boss.PlayTimeline(7737), "Omega-F leaves");
            timeline.At(41.05, () => _clone.Despawn(), "Remove the Omega clone");

            void Leave()
            {
                boss.FollowTopEnmity = EnmityFollowMode.Disabled;
                boss.SetTargetable(false);
                boss.PlayTimeline(7737);
            }

            void ShowMale()
            {
                boss.ActorSetPos(new Vector3(Center + Polar(20, MaleNorth), 0), inward);
                boss.PlayTimeline(7747);
            }
        }
    }
}
