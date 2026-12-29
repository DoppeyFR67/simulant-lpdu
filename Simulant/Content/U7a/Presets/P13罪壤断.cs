using Simulant.Content.U7a.EntityDefs;
using Simulant.Content.U7a.ActionDefs;
using Simulant.Content.U7a.Mechanics;
using Simulant.Core.Environment;
using Simulant.Core;
using Simulant.Simulation.Geometry;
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
    [PhaseSelectionOrder(1.3)]
    internal sealed class P13罪壤断 : U7aPreset
    {
        public override string Name => "P1-3 Fall of Faith";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 11, 22);
        public override PhaseData Phase => Scene.P1;
        public override string Description => "Not finished yet.\n\nThe four fire / lightning tethers of Fall of Faith. By default you line up east and west. Odd tethers go to A, even tethers to C. After all four are out, players without a tether fill up in the order H1 H2 T1 T2 M1 M2 R1 R2, the first two to the odd side. Fire is a 4-player stack, lightning is three baited cones.";

        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            new CheckBoxOption(nameof(EastWest), "East / west groups", false,
                "On: one row north and one row south, odd tethers go to D (west), even tethers to B (east). Off: one column west and one column east, odd tethers go to A (north), even tethers to C (south).")
        };

        private const double FirstCloneEntrance = 1.9;
        private const double CloneInterval = 2.51;
        private const double FirstLinkAt = -0.130;
        private static readonly int[] QueuePriority = { 2, 3, 0, 1, 4, 5, 6, 7 };

        private SimActor[] _clones;
        private int[] _targets;
        private int[] _free;
        private bool[] _fire;

        public bool EastWest { get; set; }
        protected override double OpeningLeadIn => 3.7;

        protected override SimActor PrepareBosses() => Scene.PrepareFatebreaker();

        protected override int HelperCount => 4;

        protected override void PrepareExercise()
        {
            var slots = Enumerable.Range(0, 8).OrderBy(_ => Random.Next()).ToArray();
            _targets = slots.Take(4).ToArray();
            _free = QueuePriority.Where(slot => !_targets.Contains(slot)).ToArray();
            _fire = Enumerable.Range(0, 4).Select(_ => Random.Next(2) == 0).ToArray();
        }

        protected override SimPosition InitialPartyPosition(int slot)
        {
            var index = Array.IndexOf(QueuePriority, slot);
            var offset = new Vector2(index < 4 ? -7 : 7, (index % 4 - 1.5f) * 3);
            return Spot(Center + Orient(offset, EastWest), 0.2f);
        }

        protected override void PrepareAdditionalActors()
        {
            var position = Center + new Vector2(0, -30);
            _clones = Scene.EntityManager.PrepareNpcs(Enumerable.Range(0, 3)
                .Select(_ => Npcs.绝命战士分身.At(position)).ToArray());
        }

        protected override void BeforeMainTimeline()
        {
            ScheduleAtOrNow(-3.7, () => MoveAll(InitialPartyPosition, FirstLinkAt, 9, urgent: true), "Fall of Faith line-up");
            foreach (var time in new[] { -3.615, -0.573 })
                ScheduleAtOrNow(time, AutoAttack, "Fatebreaker auto-attack");
            ScheduleAtOrNow(FirstLinkAt, () => Link(0, Boss, FirstLinkAt), "Fall of Faith tether 1");
        }

        private void AutoAttack() => AttackTopEnmity(Actions.AutoAttack_P1);

        protected override SimTimeline BuildExercise()
        {
            var timeline = new SimTimeline().At(0, BuildFallOfFaith(Boss, 0));
            for (var i = 0; i < _clones.Length; i++)
            {
                var entrance = FirstCloneEntrance + CloneInterval * i;
                var wave = i + 1;
                var clone = _clones[i];
                var dir8 = 2 - wave;
                var point = Center + PolarDir8(20, dir8);
                var tetherAt = entrance + 1.135;
                timeline.At(entrance, () => clone.ActorSetPos(new Vector3(point, 0), (float)(dir8 + 4).Dir8ToRad()), "Clone moves to its entrance")
                    .After(0.1, () =>
                    {
                        clone.PlayTimeline(7747);
                        clone.SetEnemyListVisibility(true);
                    }, "Fatebreaker's image appears")
                    .At(tetherAt, () => Link(wave, clone, tetherAt), "Fall of Faith tether")
                    .At(tetherAt + 0.055, BuildFallOfFaith(clone, wave));
            }

            timeline.At(13.56, () => PositionSide(2, 14.92, 19.1), "Odd side moves");
            timeline.At(16.69, () => PositionSide(3, 17.45, 21.6), "Even side moves");
            timeline.At(22.670, AutoAttack, "Fatebreaker auto-attack");
            timeline.At(24.45, Complete, "Fall of Faith ends");
            return timeline;
        }

        private SimTimeline BuildFallOfFaith(SimActor caster, int wave)
        {
            var timeline = 罪壤断.Build(this, caster, Group(wave), _fire[wave]);
            if (!_fire[wave])
            {
                const double hit = 罪壤断.HitAt;
                timeline.At(罪壤断.LockAt, () => PositionSide(wave, hit - 0.2, hit + 0.45, spread: true),
                    "Back of the lightning line spreads to both sides");
            }

            if (wave != 0)
            {
                timeline.At(罪壤断.HitAt + 1.72, () => caster.PlayTimeline(7737), "Fatebreaker's image leaves")
                    .After(1.1, () => caster.SetEnemyListVisibility(false), "Clone leaves the enemy list")
                    .After(0.4, () => caster.Despawn(), "Remove the clone");
            }
            return timeline;
        }

        private void Link(int wave, SimActor actor, double at)
        {
            var target = _targets[wave];
            actor.TetherTo(Scene.Party[target], _fire[wave] ? 249u : 287u);
            var side = wave % 2;
            MoveInLine(target, side, wave / 2, at + 3, side == 0 ? 13.4 : 16.5);

            if (wave == _targets.Length - 1)
            {
                for (var i = 0; i < _free.Length; i++)
                    MoveInLine(_free[i], i / 2, 2 + i % 2, at + 3, i < 2 ? 13.4 : 16.5);
            }
        }

        private int[] Group(int wave)
        {
            var side = wave % 2;
            return new[] { _targets[wave], _targets[wave ^ 2], _free[side * 2], _free[side * 2 + 1] };
        }

        private void PositionSide(int wave, double arrive, double hold, bool spread = false)
        {
            var group = Group(wave);
            for (var i = spread ? 2 : 0; i < group.Length; i++)
                MoveInLine(group[i], wave, i, arrive, hold, spread);
        }

        private void MoveInLine(int slot, int wave, int index, double arrive, double hold, bool spread = false)
            => Move(slot, Spot(Center + Position(wave, index, !spread, EastWest), 0.2f), arrive, hold, urgent: true);

        private static Vector2 Orient(Vector2 offset, bool eastWest) => eastWest ? new Vector2(offset.Y, offset.X) : offset;

        internal static Vector2 Position(int wave, int index, bool stack, bool eastWest)
        {
            var side = wave % 2 == 0 ? -1 : 1;
            if (index < 2)
                return Orient(new Vector2(0, side * (index == 0 ? 5 : 8)), eastWest);
            var across = index == 2 ? -side : side;
            var offset = stack ? new Vector2(across * 0.75f, side * 9) : new Vector2(across * 2.8f, side * 5);
            return Orient(offset, eastWest);
        }
    }
}
