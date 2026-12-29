using Simulant.Core.Entity;
using Simulant.Simulation.Runtime.PlayerActions;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ActionEffect = Simulant.Game.FFCS.Client.Game.Character.ActionEffectHandler.Effect;
using Job = Simulant.Game.FFCS.Client.Game.Character.Job;

namespace Simulant.Simulation.Runtime
{
    /// <summary>What the healer bot does besides its planned mitigation.</summary>
    internal enum CoHealerMode
    {
        Full,
        MitsOnly,
        Nothing
    }

    /// <summary>
    /// The bots' side of healing: everyone presses their mitigation from the plan, and the healer bot heals.
    /// Never acts for the player. Potencies are in the numbers of the kits, 25 per potency.
    /// </summary>
    internal sealed class PartySupport
    {
        /// <summary>Mitigation goes up this long before the hit it is for.</summary>
        private const double Lead = 2.5;
        /// <summary>A planned press that is still on cooldown waits up to this long, like people who press it on cooldown.</summary>
        private const double Patience = 8;
        private const double GcdSeconds = 2.5;
        private const double WeaveSeconds = 0.8;
        private const float HealRange = 20;
        private const float BuffRange = 30;

        private sealed class Skill
        {
            internal uint Action;
            internal double Recast;
            internal Action<SimActor> Use;
        }

        private readonly HealingPractice _practice;
        private readonly SimEntityManager _entities;
        private readonly int _self;
        private readonly CoHealerMode _mode;
        private readonly Dictionary<string, Skill> _skills;
        private readonly Dictionary<(int Slot, string Skill), double> _readyAt = new Dictionary<(int, string), double>();
        private readonly List<SimScheduledAction> _planned = new List<SimScheduledAction>();
        private double _nextGcd, _nextWeave, _lilyAt, _aetherAt, _bellUntil, _nextBell;
        private int _lilies = 3, _aether = 3, _bellStacks;

        internal PartySupport(HealingPractice practice, int self, CoHealerMode mode)
        {
            _practice = practice;
            _entities = practice.Entities;
            _self = self;
            _mode = mode;
            _skills = CreateSkills();
            practice.Polled += Heal;
            practice.PartyDamaged += RingBell;
            practice.BusterStarted += GuardTank;
        }

        private double Now => _entities.Scheduler.ElapsedSeconds;
        private SimActor Actor(int slot) => _entities.Party[slot];
        private IEnumerable<SimActor> Alive => _entities.Party.Where(actor => actor.IsActive && actor.Entity.Hp != 0);
        private static double Share(SimActor actor) => (double)actor.Entity.Hp / Math.Max(1, actor.Entity.MaxHp);
        private static bool IsTank(int slot) => slot < 2;
        private IEnumerable<SimActor> InRange(SimActor source, float range)
            => Alive.Where(actor => Vector2.Distance(actor.Pos, source.Pos) <= range);

        #region Plan

        /// <summary>Queues the presses of a phase. Times are relative to origin, on the clock of the fight.</summary>
        internal void StartPhase(IEnumerable<(double At, string Who, string[] Skills)> plan, double origin)
        {
            foreach (var node in _planned)
                node.Cancel();
            _planned.Clear();
            foreach (var press in plan)
            {
                var slot = FindSlot(press.Who);
                if (slot < 0 || slot == _self || slot == 2 + (_self == 2 ? 1 : 0) && _mode == CoHealerMode.Nothing)
                    continue;
                for (var i = 0; i < press.Skills.Length; i++)
                {
                    var skill = press.Skills[i];
                    var at = origin + press.At - Lead + i * 0.6 - (press.Skills.Length - 1) * 0.6;
                    if (at > Now)
                        _planned.Add(_entities.Scheduler.Schedule(at, () => UsePlanned(slot, skill), "Mitigation plan"));
                }
            }
        }

        /// <summary>Healer rows belong to a job, all others to a spot. -1 when nobody plays it.</summary>
        private int FindSlot(string who)
        {
            switch (who)
            {
                case "T1": return 0;
                case "T2": return 1;
                case "M1": return 4;
                case "M2": return 5;
                case "R1": return 6;
                case "R2": return 7;
                default:
                    var job = who == "WHM" ? Job.WHM : Job.SCH;
                    return new[] { 2, 3 }.Where(slot => Actor(slot).Job == job).DefaultIfEmpty(-1).First();
            }
        }

        private bool IsReady(int slot, string name) => !_readyAt.TryGetValue((slot, name), out var at) || at <= Now;

        private void UsePlanned(int slot, string name)
        {
            if (!IsReady(slot, name) && _readyAt[(slot, name)] - Now <= Patience)
                _planned.Add(_entities.Scheduler.Schedule(_readyAt[(slot, name)] + 0.05, () => TryUse(slot, name), "Mitigation plan"));
            else
                TryUse(slot, name);
        }

        private bool TryUse(int slot, string name)
        {
            var actor = Actor(slot);
            if (!actor.IsActive || actor.Entity.Hp == 0)
                return false;

            Skill skill;
            if (name.StartsWith("Short "))
            {
                var target = Actor(name == "Short R1" ? 6 : 7);
                skill = ShortCooldown(actor.Job, target);
            }
            else if (name == "Party")
                skill = PartyMitigation(actor.Job);
            else
                _skills.TryGetValue(name, out skill);

            if (skill == null || !IsReady(slot, name))
                return false;
            _readyAt[(slot, name)] = Now + skill.Recast;
            _entities.PlayBotAction(actor, skill.Action);
            skill.Use(actor);
            return true;
        }

        #endregion

        #region Skills

        private Dictionary<string, Skill> CreateSkills()
        {
            var skills = new Dictionary<string, Skill>();
            void Add(string name, uint action, double recast, Action<SimActor> use)
                => skills.Add(name, new Skill { Action = action, Recast = recast, Use = use });

            // Mitigation
            Add("Reprisal", 7535, 60, actor => WeakenBosses(actor, 1193, 10));
            Add("Feint", 7549, 90, actor => WeakenBosses(actor, 1195, 10));
            Add("Addle", 7560, 90, actor => WeakenBosses(actor, 1203, 10));
            Add("Dismantle", 2887, 120, actor => WeakenBosses(actor, 860, 10));
            Add("Magick Barrier", 25857, 120, actor => BuffParty(actor, 2707, 10));
            Add("Passage of Arms", 7385, 120, actor => BuffParty(actor, 1176, 6, exceptSelf: true));

            // White Mage
            Add("Temperance", 16536, 120, actor =>
            {
                _entities.GiveStatus(actor, actor, 1872, 20);
                BuffParty(actor, 1873, 22);
            });
            Add("Liturgy of the Bell", 25862, 180, actor =>
            {
                _entities.GiveStatus(actor, actor, 2709, 20);
                _bellUntil = Now + 20;
                _bellStacks = 5;
            });
            Add("Asylum", 3569, 90, actor => Regenerate(actor, 1911, 24, 100));
            Add("Assize", 3571, 40, actor => HealParty(actor, 3571, 400, 15));
            Add("Afflatus Rapture", 16534, 0, actor => HealParty(actor, 16534, 400, HealRange));
            Add("Medica II", 133, 0, actor =>
            {
                HealParty(actor, 133, 250, HealRange);
                Regenerate(actor, 150, 15, 150);
            });
            Add("Cure III", 131, 0, actor => HealParty(actor, 131, 600, 10));

            // Scholar
            Add("Sacred Soil", 188, 30, actor =>
            {
                BuffParty(actor, 299, 17);
                Regenerate(actor, 1944, 15, 100);
            });
            Add("Expedient", 25868, 120, actor => BuffParty(actor, 2711, 20));
            Add("Fey Illumination", 16538, 120, actor => BuffParty(actor, 317, 20));
            Add("Consolation", 16546, 5, actor =>
            {
                HealParty(actor, 16546, 250, BuffRange);
                ShieldParty(actor, 1917, 30, 250);
            });
            // Adloquium with Recitation always crits: 300 potency, 180% of it as a shield, half as much again for the crit.
            Add("Crit Spreadlo", 3585, 60, actor => ShieldParty(actor, 297, 30, 300 * 180 / 100 * 155 / 100));
            Add("Succor", 186, 0, actor =>
            {
                HealParty(actor, 186, 200, HealRange);
                ShieldParty(actor, 297, 30, 320);
            });
            Add("Indomitability", 3583, 30, actor => HealParty(actor, 3583, 400, 15));
            Add("Fey Blessing", 16543, 60, actor => HealParty(actor, 16543, 320, HealRange));
            Add("Whispering Dawn", 16537, 60, actor => Regenerate(actor, 315, 21, 80));
            return skills;
        }

        private static Skill Create(uint action, double recast, Action<SimActor> use)
            => new Skill { Action = action, Recast = recast, Use = use };

        private Skill PartyMitigation(Job job)
        {
            switch (job)
            {
                case Job.PLD: return Create(3540, 90, actor => ShieldParty(actor, 1362, 30, 0));
                case Job.WAR: return Create(7388, 90, actor => ShieldParty(actor, 1457, 30, 0));
                case Job.DRK: return Create(16471, 90, actor => BuffParty(actor, 1894, 15));
                case Job.GNB: return Create(16160, 90, actor => BuffParty(actor, 1839, 15));
                case Job.BRD: return Create(7405, 90, actor => BuffParty(actor, 1934, 15));
                case Job.MCH: return Create(16889, 90, actor => BuffParty(actor, 1951, 15));
                case Job.DNC: return Create(16012, 90, actor => BuffParty(actor, 1826, 15));
                default: return null;
            }
        }

        private Skill ShortCooldown(Job job, SimActor target)
        {
            switch (job)
            {
                case Job.PLD: return Create(7382, 10, actor => _entities.GiveStatus(actor, target, 1174, 8));
                case Job.WAR: return Create(16464, 25, actor => _entities.GiveStatus(actor, target, 2679, 8));
                case Job.DRK: return Create(7393, 15, actor => _entities.GiveStatus(actor, target, 1178, 7, isShield: true));
                case Job.GNB: return Create(25758, 25, actor =>
                {
                    _entities.GiveStatus(actor, target, 2683, 8);
                    _entities.GiveStatus(actor, target, 2684, 4);
                });
                default: return null;
            }
        }

        private void WeakenBosses(SimActor source, ushort status, float seconds)
        {
            foreach (var boss in _entities.Bosses)
                _entities.GiveStatus(source, boss, status, seconds);
        }

        private void BuffParty(SimActor source, ushort status, float seconds, bool exceptSelf = false)
        {
            foreach (var actor in InRange(source, BuffRange).Where(actor => !exceptSelf || actor != source).ToArray())
                _entities.GiveStatus(source, actor, status, seconds);
        }

        private void ShieldParty(SimActor source, ushort status, float seconds, uint potency)
        {
            foreach (var actor in InRange(source, BuffRange).ToArray())
                _entities.GiveStatus(source, actor, status, seconds, isShield: true, shield: potency * HealingPractice.KitHpPerPotency);
        }

        private void Regenerate(SimActor source, ushort status, float seconds, uint potency)
        {
            foreach (var actor in InRange(source, BuffRange).ToArray())
                _entities.SetPeriodicStatus(actor, status, seconds, 0, source, potency * HealingPractice.KitHpPerPotency, true);
        }

        private void HealParty(SimActor source, uint action, uint potency, float range)
            => Heal(source, action, potency, InRange(source, range).ToArray());

        private void Heal(SimActor source, uint action, uint potency, params SimActor[] targets)
        {
            var hits = PlayerActionRules.CreateHits(targets.Select(target => target.Entity));
            foreach (var hit in hits)
                PlayerActionRules.AddHealing(hit.Effects, potency * HealingPractice.KitHpPerPotency);
            _entities.ResolveActionResults(source.Entity, null, targets.Length == 1 ? targets[0].Entity : source.Entity, action,
                (IReadOnlyList<(Character, List<ActionEffect>)>)hits);
        }

        #endregion

        #region Healer bot

        /// <summary>Looks at the party twice a second and heals like a sensible partner, one GCD and one weave at a time.</summary>
        private void Heal()
        {
            var slot = _self == 2 ? 3 : 2;
            if (_mode != CoHealerMode.Full || _entities.Party.Count != 8)
                return;
            var healer = Actor(slot);
            if (!healer.IsActive || healer.Entity.Hp == 0)
                return;

            var now = Now;
            if (_lilies < 3 && now >= _lilyAt)
            {
                _lilies++;
                _lilyAt = now + 20;
            }
            if (now >= _aetherAt)
            {
                _aether = 3;
                _aetherAt = now + 60;
            }

            var white = healer.Job == Job.WHM;
            var party = Alive.ToArray();
            if (party.Length == 0)
                return;
            var average = party.Average(actor => Share(actor));
            var hurt = party.Count(actor => Share(actor) < 0.85);
            var weakest = party.OrderBy(actor => Share(actor)).First();
            var tank = party.Where(actor => IsTank(_entities.Party.IndexOf(actor))).OrderBy(actor => Share(actor)).FirstOrDefault();

            if (now >= _nextWeave && Weave(slot, healer, white, average, hurt, weakest, tank))
                _nextWeave = now + WeaveSeconds;
            if (now >= _nextGcd && Cast(slot, healer, white, average, hurt, weakest, tank))
                _nextGcd = now + GcdSeconds;
        }

        private bool Weave(int slot, SimActor healer, bool white, double average, int hurt, SimActor weakest, SimActor tank)
        {
            if (white)
            {
                if (Share(weakest) < 0.25 && UseOn(slot, "Benediction", 140, 180, weakest, 10000))
                    return true;
                if (Share(weakest) < 0.45 && UseOn(slot, "Tetragrammaton", 3570, 60, weakest, 700))
                    return true;
                if (hurt >= 4 && average < 0.75 && TryUse(slot, "Assize"))
                    return true;
                return tank != null && Share(tank) < 0.8 && UseShield(slot, "Divine Benison", 7432, 30, tank, 1218, 500);
            }

            if (_aether > 0 && Share(weakest) < 0.4 && UseOn(slot, "Lustrate", 189, 1, weakest, 600))
            {
                _aether--;
                return true;
            }
            if (hurt >= 4 && average < 0.7 && _aether > 0 && TryUse(slot, "Indomitability"))
            {
                _aether--;
                return true;
            }
            if (hurt >= 4 && average < 0.8 && (TryUse(slot, "Fey Blessing") || TryUse(slot, "Whispering Dawn")))
                return true;
            return false;
        }

        private bool Cast(int slot, SimActor healer, bool white, double average, int hurt, SimActor weakest, SimActor tank)
        {
            if (healer.IsMoving && !(white && _lilies > 0))
                return false;
            if (hurt >= 4 && average < 0.85)
            {
                if (!white)
                    return TryUse(slot, "Succor");
                if (_lilies > 0 && TryUse(slot, "Afflatus Rapture"))
                {
                    if (_lilies == 3)
                        _lilyAt = Now + 20;
                    _lilies--;
                    return true;
                }
                return average < 0.5 && TryUse(slot, "Cure III") || TryUse(slot, "Medica II");
            }
            if (Share(weakest) < 0.5)
                return white ? UseOn(slot, "Cure II", 135, 0, weakest, 800) : UseShield(slot, "Adloquium", 185, 0, weakest, 297, 540, heal: 300);
            if (white && tank != null && Share(tank) < 0.9 && IsReady(slot, "Regen"))
            {
                _readyAt[(slot, "Regen")] = Now + 18;
                _entities.PlayBotAction(healer, 137);
                _entities.SetPeriodicStatus(tank, 158, 18, 0, healer, 250 * HealingPractice.KitHpPerPotency, true);
                return true;
            }
            return false;
        }

        private bool UseOn(int slot, string name, uint action, double recast, SimActor target, uint potency)
        {
            if (!IsReady(slot, name))
                return false;
            _readyAt[(slot, name)] = Now + recast;
            Heal(Actor(slot), action, potency, target);
            return true;
        }

        private bool UseShield(int slot, string name, uint action, double recast, SimActor target, ushort status, uint potency, uint heal = 0)
        {
            if (!IsReady(slot, name))
                return false;
            _readyAt[(slot, name)] = Now + recast;
            if (heal > 0)
                Heal(Actor(slot), action, heal, target);
            else
                _entities.PlayBotAction(Actor(slot), action);
            _entities.GiveStatus(Actor(slot), target, status, status == 1218 ? 15 : 30, isShield: true, shield: potency * HealingPractice.KitHpPerPotency);
            return true;
        }

        /// <summary>The bell answers damage to its White Mage, at most once a second and five times.</summary>
        private void RingBell()
        {
            if (_bellStacks <= 0 || Now > _bellUntil || Now < _nextBell)
                return;
            var healer = Alive.FirstOrDefault(actor => actor.Job == Job.WHM && _entities.Party.IndexOf(actor) != _self);
            if (healer == null)
                return;
            _bellStacks--;
            _nextBell = Now + 1;
            HealParty(healer, 25863, 400, HealRange);
        }

        /// <summary>Bot tanks use their own cooldowns for every tankbuster.</summary>
        private void GuardTank(SimActor tank)
        {
            if (_entities.Party.IndexOf(tank) == _self)
                return;
            _entities.GiveStatus(tank, tank, 1191, 8);
            switch (tank.Job)
            {
                case Job.PLD:
                    _entities.GiveStatus(tank, tank, 74, 8);
                    _entities.GiveStatus(tank, tank, 2674, 8);
                    break;
                case Job.WAR:
                    _entities.GiveStatus(tank, tank, 89, 8);
                    _entities.GiveStatus(tank, tank, 2678, 8);
                    break;
                case Job.DRK:
                    _entities.GiveStatus(tank, tank, 747, 8);
                    _entities.GiveStatus(tank, tank, 2682, 8);
                    break;
                default:
                    _entities.GiveStatus(tank, tank, 1834, 8);
                    _entities.GiveStatus(tank, tank, 2683, 8);
                    break;
            }
        }

        #endregion
    }
}
