using Simulant.Content.U6b.Mechanics;
using Simulant.Core;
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
using Job = Simulant.Game.FFCS.Client.Game.Character.Job;
using static Simulant.Content.U6b.Scene;

namespace Simulant.Content.U6b.Presets
{
    /// <summary>
    /// The whole fight in one session. Every phase is the existing full phase preset; this one only chains them, so party,
    /// cooldowns, MP and statuses carry over like in the real fight.
    /// </summary>
    [PhaseSelectionOrder(0.1)]
    internal sealed class FullFight : U6bPreset
    {
        // P3 runs straight into P4, so they are one preset.
        internal enum FightPhase
        {
            P1,
            P2,
            P3,
            P5,
            P6
        }

        public override PhaseData Phase => Scene.P1;
        public override string Name => "FULL FIGHT (P1 to P6)";
        public override string Author => "LPDU build";
        public override DateTime LastUpdated => new DateTime(2026, 12, 29);
        public override string Description =>
            "The whole fight without a break. Uses the options you set in the single mechanics.\n" +
            "P1 starts with a countdown, for example /cd 10. Every later phase starts by itself.";

        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            Choice(nameof(StartAt), "Start at", FightPhase.P1,
                (FightPhase.P1, "P1 (from the pull)"),
                (FightPhase.P2, "P2"),
                (FightPhase.P3, "P3"),
                (FightPhase.P5, "P5"),
                (FightPhase.P6, "P6")),
            new CheckBoxOption(nameof(IgnoreMistakes), "Keep going after mistakes", true,
                "Mistakes are still written to chat, but the fight goes on. Off: a wipe mistake stops the sim."),
            new CheckBoxOption(nameof(RealDamage), "Real damage (healing practice)", true,
                "Attacks take real HP, shields and mits count, and heals are scaled to best in slot gear."),
            Choice(nameof(CoHealer), "Healer bot", CoHealerMode.Full, "Mits always follow the LPDU TOP Mitigation Sheet.",
                (CoHealerMode.Full, "Heals and mits"),
                (CoHealerMode.MitsOnly, "Only mits, you heal alone"),
                (CoHealerMode.Nothing, "Does nothing"))
        };

        internal FightPhase StartAt { get; set; }
        internal bool IgnoreMistakes { get; set; } = true;
        internal bool RealDamage { get; set; } = true;
        internal CoHealerMode CoHealer { get; set; }

        private HealingPractice _practice;
        private PartySupport _support;

        private FightPhase _current;

        /// <summary>Only P1 waits for a countdown.</summary>
        public override bool ManualStart => StartAt == FightPhase.P1;
        protected override int HelperCount => 32;

        /// <summary>
        /// The jobs the LPDU sheet makes full use of. The healer bot is a White Mage for a shield healer and a Scholar for a pure healer.
        /// </summary>
        protected override IReadOnlyList<AutoRole> PartyRoles
        {
            get
            {
                if (!RealDamage)
                    return null;
                var mine = _host.EntityProvider.GetMyself()?.Job;
                var shield = mine == Job.SCH || mine == Job.SGE;
                return new[]
                {
                    AutoRole.Fixed(Job.GNB), AutoRole.Fixed(Job.PLD),
                    AutoRole.Fixed(Self == 3 && !shield ? Job.SCH : Job.WHM), AutoRole.Fixed(Self == 2 && shield ? Job.WHM : Job.SCH),
                    AutoRole.Fixed(Job.NIN), AutoRole.Fixed(Job.RPR), AutoRole.Fixed(Job.MCH), AutoRole.Fixed(Job.RDM)
                };
            }
        }

        protected override void OptionsLoaded()
        {
            if (RealDamage)
                Scene.EntityManager.Practice = _practice = new HealingPractice(Scene.EntityManager, Self, IgnoreMistakes, Random.Next(),
                    text => GameChat.SendEcho(text, playSound: true));
        }

        /// <summary>Every phase starts its own clock, and the mitigation plan runs on it.</summary>
        private void StartClock()
        {
            if (_practice == null)
                return;
            if (_support == null)
            {
                _support = new PartySupport(_practice, Self, CoHealer);
                _practice.Start();
            }
            _practice.SetAttacks(Attacks(_current));
            _support.StartPhase(Plan(_current).Select(press => (press.At, press.Who, press.Skills)), Origin);
        }

        private static IReadOnlyDictionary<uint, AttackDamage> Attacks(FightPhase phase)
        {
            switch (phase)
            {
                case FightPhase.P1:
                    return TopHealing.P1;
                case FightPhase.P2:
                    return TopHealing.P2;
                case FightPhase.P3:
                    return TopHealing.P3;
                case FightPhase.P5:
                    return TopHealing.P5;
                default:
                    return TopHealing.P6;
            }
        }

        private static TopHealing.Press[] Plan(FightPhase phase)
        {
            switch (phase)
            {
                case FightPhase.P1:
                    return TopHealing.PlanP1;
                case FightPhase.P2:
                    return TopHealing.PlanP2;
                case FightPhase.P3:
                    return TopHealing.PlanP3;
                case FightPhase.P5:
                    return TopHealing.PlanP5;
                default:
                    return TopHealing.PlanP6;
            }
        }

        protected override void PrepareBosses()
        {
            if (StartAt == FightPhase.P1)
                base.PrepareBosses();
        }

        internal override SimPosition InitialPartyPosition(int slot)
            => StartAt == FightPhase.P1 ? base.InitialPartyPosition(slot) : SimPosition.Ellipse(Center, 6);

        protected override void SetOpeningEnmity()
        {
            if (StartAt == FightPhase.P1)
                base.SetOpeningEnmity();
        }

        internal override SimTimeline BuildExercise()
        {
            _current = StartAt;
            ChainPhases(IgnoreMistakes, Advance, StartClock);
            if (StartAt == FightPhase.P1)
            {
                StartClock();
                return CreateSubPreset<P1完整>().BuildExercise();
            }
            return new SimTimeline().At(0, () => Begin(StartAt), "First phase");
        }

        /// <summary>Called when a phase is over. False ends the sim.</summary>
        private bool Advance()
        {
            if (_current == FightPhase.P6)
            {
                if (_practice != null)
                    GameChat.SendEcho(_practice.Summarize());
                return false;
            }

            var done = Bosses(_current);
            var next = _current + 1;
            _host.LogSim($"{_current} done, {next} is next.");
            Scene.EntityManager.SetCombatTarget(null);
            Scheduler.ScheduleAfter(1.5, () => Remove(done), "Old bosses leave");
            Scheduler.ScheduleAfter(Pause(next), () => Begin(next), "Next phase");
            return true;
        }

        private static double Pause(FightPhase next)
        {
            switch (next)
            {
                case FightPhase.P2:
                    return 4;
                case FightPhase.P3:
                    return 0.2; // Omega is already standing in the middle.
                default:
                    return 2;
            }
        }

        private void Begin(FightPhase phase)
        {
            _current = phase;
            var transition = StartAt != phase;
            switch (phase)
            {
                case FightPhase.P2:
                    CreateSubPreset<P2完整>().ContinueFight();
                    break;
                case FightPhase.P3:
                    // The transition at the end of P2 has already changed the arena.
                    CreateSubPreset<P34完整>().ContinueFight(changeArena: !transition);
                    break;
                case FightPhase.P5:
                    CreateSubPreset<P5完整>().ContinueFight();
                    break;
                case FightPhase.P6:
                    // Blind Faith throws everyone to the south wall, so nobody has to walk there.
                    CreateSubPreset<P6完整>().ContinueFight(placeParty: true);
                    break;
            }
        }

        private SimActor[] Bosses(FightPhase phase)
        {
            switch (phase)
            {
                case FightPhase.P1:
                    return new[] { Scene.OmegaP1 };
                case FightPhase.P2:
                    return new[] { Scene.OmegaM2F, Scene.OmegaF2M, Scene.OpticalUnit };
                case FightPhase.P3:
                    return new[] { Scene.OmegaP34 };
                case FightPhase.P5:
                    return new[] { Scene.OmegaM, Scene.OmegaF };
                default:
                    return Array.Empty<SimActor>();
            }
        }

        private static void Remove(IEnumerable<SimActor> bosses)
        {
            foreach (var boss in bosses.Where(boss => boss?.IsActive == true))
                boss.Despawn();
        }

        /// <summary>The later phases changed weather and music, and only this preset knows what P1 had.</summary>
        protected override void OnStop()
        {
            _practice?.Dispose();
            if (!IsCurrentWorld)
                return;
            _host.EnvironmentService.SetWeather(Phase.Weather, 0);
            _host.EnvironmentService.SetBgm(Phase.BGM);
        }
    }
}
