using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Game;
using Simulant.Game.Data;
using Simulant.Game.FFCS.Client.Game;
using Simulant.Simulation.Checks;
using Simulant.Simulation.Runtime.PlayerActions;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using ActionEffect = Simulant.Game.FFCS.Client.Game.Character.ActionEffectHandler.Effect;
using Job = Simulant.Game.FFCS.Client.Game.Character.Job;

namespace Simulant.Simulation.Runtime
{
    /// <summary>Damage of one attack before mitigation. For a shared hit, the numbers are what one of Shared players takes.</summary>
    internal sealed class AttackDamage
    {
        internal readonly string Name;
        internal readonly uint Party;
        internal readonly uint Tank;
        internal readonly bool Physical;
        internal readonly int Shared;
        /// <summary>A tankbuster. Bot tanks always have an answer to it.</summary>
        internal readonly bool Buster;

        internal AttackDamage(string name, uint party, uint tank, bool physical = false, int shared = 0, bool buster = false)
        {
            Name = name;
            Party = party;
            Tank = tank;
            Physical = physical;
            Shared = shared;
            Buster = buster;
        }
    }

    /// <summary>
    /// Real damage for a simulated fight: raw damage, mitigations, shields, deaths, and healing with best in slot gear.
    /// Only active while the preset asks for it. Everything runs on the scheduler thread of the fight.
    /// </summary>
    internal sealed class HealingPractice : IDisposable
    {
        /// <summary>The kits of the simulator heal 25 HP per potency. Level 90 healers in best in slot heal about 32 without a crit.</summary>
        internal const uint KitHpPerPotency = 25;
        private const uint GearHpPerPotency = 32;
        private const double PollSeconds = 0.5;
        private const double DefaultHitDelay = 0.6;
        private const double BusterLimit = 0.8;

        internal static HealingPractice Current { get; private set; }

        private readonly SimEntityManager _entities;
        private IReadOnlyDictionary<uint, AttackDamage> _attacks = new Dictionary<uint, AttackDamage>();
        private readonly int _self;
        private readonly bool _keepGoing;
        private readonly Action<string> _report;
        private readonly Random _random;
        private readonly Dictionary<SimActor, byte> _shieldBars = new Dictionary<SimActor, byte>();
        private readonly List<string> _deaths = new List<string>();
        private SimScheduledAction _poll;
        private bool _disposed;

        /// <summary>Raised right before a tankbuster is worked out.</summary>
        internal event Action<SimActor> BusterStarted;
        internal event Action PartyDamaged;
        internal event Action Polled;

        internal SimEntityManager Entities => _entities;
        internal IReadOnlyList<string> Deaths => _deaths;

        internal HealingPractice(SimEntityManager entities, int self, bool keepGoing, int seed, Action<string> report)
        {
            _entities = entities;
            _self = self;
            _keepGoing = keepGoing;
            _report = report;
            _random = new Random(seed);
            Current = this;
        }

        /// <summary>A bot tank takes a shared hit alone on purpose and presses the same cooldowns as for a tankbuster.</summary>
        internal void Guard(SimActor tank) => BusterStarted?.Invoke(tank);

        internal void Start()
        {
            foreach (var actor in _entities.Party)
                if (actor.Entity.Hp < actor.Entity.MaxHp)
                    actor.SetHp(actor.Entity.MaxHp);
            Poll();
        }

        /// <summary>The same attack can hit harder in another phase, so every phase has its own table.</summary>
        internal void SetAttacks(IReadOnlyDictionary<uint, AttackDamage> attacks) => _attacks = attacks;

        public void Dispose()
        {
            _disposed = true;
            _poll?.Cancel();
            // The bots are removed after the fight, but the player keeps the character.
            if (_self < _entities.Party.Count && _entities.Party[_self].IsActive)
            {
                var player = _entities.Party[_self].Entity;
                player.SetNetworkVitals(player.MaxHp);
                player.ActorControl(ActorControlCategory.SetShieldPercent, 0);
            }
            if (ReferenceEquals(Current, this))
                Current = null;
        }

        #region Gear

        /// <summary>Max HP in The Omega Protocol, read from real parties in current gear.</summary>
        internal static uint GetMaxHp(Job job)
        {
            switch (job)
            {
                case Job.PLD:
                case Job.DRK:
                    return 117411;
                case Job.WAR:
                    return 117445;
                case Job.GNB:
                    return 116338;
                case Job.WHM:
                case Job.AST:
                    return 74713;
                case Job.SCH:
                case Job.SGE:
                    return 74737;
                case Job.DRG:
                    return 82546;
                case Job.BRD:
                case Job.MCH:
                case Job.DNC:
                    return 81687;
                case Job.BLM:
                case Job.RDM:
                case Job.PCT:
                    return 74689;
                case Job.SMN:
                    return 74106;
                default:
                    return 81744;
            }
        }

        /// <summary>Healers and casters wear better magic defence than melee and ranged.</summary>
        private static double MagicDefence(Job job)
        {
            switch (job)
            {
                case Job.WHM:
                case Job.SCH:
                case Job.AST:
                case Job.SGE:
                case Job.BLM:
                case Job.SMN:
                case Job.RDM:
                case Job.PCT:
                    return 0.93;
                default:
                    return 1;
            }
        }

        private static bool IsTank(Job job) => job == Job.PLD || job == Job.WAR || job == Job.DRK || job == Job.GNB;

        /// <summary>Turns a heal of the simulator's kits into what it heals in best in slot gear.</summary>
        internal static uint ScaleHeal(uint amount)
            => Current == null ? amount : (uint)((ulong)amount * GearHpPerPotency / KitHpPerPotency);

        /// <summary>For heals that are a share of max HP, so that gear does not change them.</summary>
        internal static uint Unscaled(uint amount)
            => Current == null ? amount : (uint)((ulong)amount * KitHpPerPotency / GearHpPerPotency);

        #endregion

        #region Mitigation

        // Share of physical and magic damage that is taken off, at level 90.
        private static readonly Dictionary<ushort, (double Physical, double Magic)> PlayerCuts = new Dictionary<ushort, (double, double)>
        {
            [1873] = (.10, .10), // Temperance
            [299] = (.10, .10), // Sacred Soil
            [317] = (0, .05), // Fey Illumination
            [1875] = (0, .05), // Seraphic Illumination
            [2711] = (.10, .10), // Expedient
            [849] = (.10, .10), // Collective Unconscious
            [2618] = (.10, .10), // Kerachole
            [3003] = (.10, .10), // Holos
            [1934] = (.10, .10), // Troubadour
            [1951] = (.10, .10), // Tactician
            [1826] = (.10, .10), // Shield Samba
            [2707] = (0, .10), // Magick Barrier
            [1839] = (0, .10), // Heart of Light
            [1894] = (0, .10), // Dark Missionary
            [1176] = (.15, .15), // Passage of Arms
            [1191] = (.20, .20), // Rampart
            [74] = (.30, .30), // Sentinel
            [89] = (.30, .30), // Vengeance
            [747] = (.30, .30), // Shadow Wall
            [1834] = (.30, .30), // Nebula
            [2674] = (.15, .15), // Holy Sheltron
            [2675] = (.15, .15), // Knight's Resolve
            [2678] = (.10, .10), // Bloodwhetting
            [2679] = (.10, .10), // Stem the Flow
            [746] = (0, .20), // Dark Mind
            [2682] = (.10, .10), // Oblation
            [2683] = (.15, .15), // Heart of Corundum
            [2684] = (.15, .15), // Clarity of Corundum
            [1832] = (.10, .10), // Camouflage
            [2708] = (.15, .15), // Aquaveil
            [2717] = (.10, .10), // Exaltation
            [2619] = (.10, .10), // Taurochole
            [1179] = (.20, .20), // Riddle of Earth
            [1232] = (.10, .10), // Third Eye
            [1174] = (.10, .10) // Intervention
        };

        // Bard, Machinist and Dancer mitigation do not stack with each other.
        private static readonly ushort[] RangedCuts = { 1934, 1951, 1826 };

        private static readonly Dictionary<ushort, (double Physical, double Magic)> BossCuts = new Dictionary<ushort, (double, double)>
        {
            [1193] = (.10, .10), // Reprisal
            [1195] = (.10, .05), // Feint
            [1203] = (.05, .10), // Addle
            [860] = (.10, .10) // Dismantle
        };

        /// <summary>Shields that are a share of max HP. All others carry their potency.</summary>
        private static readonly Dictionary<ushort, int> ShieldPercent = new Dictionary<ushort, int>
        {
            [1362] = 10, // Divine Veil
            [1457] = 15, // Shake It Off
            [1178] = 25, // The Blackest Night
            [2702] = 20, // Radiant Aegis
            [3686] = 20, // Tempera Coat
            [3687] = 10, // Tempera Grassa
            [168] = 30, // Manaward
            [488] = 20, // Shade Shift
            [2597] = 10 // Crest of Time Borrowed
        };

        /// <summary>Potency of shields whose packets carry no amount.</summary>
        private static readonly Dictionary<ushort, uint> ShieldPotency = new Dictionary<ushort, uint>
        {
            [1218] = 500, // Divine Benison
            [2612] = 300, // Haima
            [2613] = 200, // Panhaima
            [2680] = 400, // Stem the Tide
            [1917] = 250 // Seraphic Veil
        };

        internal static HashSet<ushort> ReadStatuses(Character actor)
        {
            var table = actor.Native.StatusManager.ReadStatusTable();
            var ids = new HashSet<ushort>();
            for (var offset = 0; table != null && offset < table.Length; offset += StatusManager.StatusSize)
            {
                var id = StatusManager.ReadStatusId(table, offset);
                if (id != 0)
                    ids.Add(id);
            }
            return ids;
        }

        /// <summary>What is left of a hit after everything on the player and on the boss. Mitigations multiply.</summary>
        internal static double GetTaken(ICollection<ushort> player, ICollection<ushort> boss, bool physical)
        {
            var taken = 1.0;
            var ranged = false;
            foreach (var id in player)
            {
                if (!PlayerCuts.TryGetValue(id, out var cut))
                    continue;
                if (Array.IndexOf(RangedCuts, id) >= 0)
                {
                    if (ranged)
                        continue;
                    ranged = true;
                }
                taken *= 1 - (physical ? cut.Physical : cut.Magic);
            }
            foreach (var id in boss)
                if (BossCuts.TryGetValue(id, out var cut))
                    taken *= 1 - (physical ? cut.Physical : cut.Magic);
            return taken;
        }

        /// <summary>Size of a new shield. potencyAmount is what the kit put into the packet, 0 when it does not know.</summary>
        internal static uint GetShield(ushort status, uint maxHp, uint potencyAmount)
        {
            if (Current == null)
                return 0;
            if (ShieldPercent.TryGetValue(status, out var percent))
                return maxHp * (uint)percent / 100;
            if (potencyAmount == 0)
                potencyAmount = (ShieldPotency.TryGetValue(status, out var potency) ? potency : 300) * KitHpPerPotency;
            return ScaleHeal(potencyAmount);
        }

        private static SimEntityManager PlayerEntities => PluginHost.Instance?.PlayerActions.Entities;

        private uint Absorb(SimActor target, uint damage)
        {
            damage = _entities.AbsorbDamage(target.Entity, damage);
            var own = PlayerEntities;
            return own == null || ReferenceEquals(own, _entities) ? damage : own.AbsorbDamage(target.Entity, damage);
        }

        internal ulong GetShieldOn(SimActor target)
        {
            var own = PlayerEntities;
            return _entities.GetShieldOn(target.Entity) +
                (own == null || ReferenceEquals(own, _entities) ? 0 : own.GetShieldOn(target.Entity));
        }

        #endregion

        #region Hits

        internal sealed class Hit
        {
            internal SimActor Target;
            internal AttackDamage Attack;
            /// <summary>After mitigation and shields. This is also the number the game shows.</summary>
            internal uint Damage;
        }

        /// <summary>Works out a hit at the moment it is decided. Null when this attack does no known damage to the party.</summary>
        internal Hit[] Roll(SimActor caster, uint actionId, ActionResult result)
        {
            if (_disposed || _entities.Party.Contains(caster))
                return null;

            if (!_attacks.TryGetValue(actionId, out var attack))
                return null;

            var targets = result.HitActors.Where(actor => actor?.IsActive == true && _entities.Party.Contains(actor)).Distinct().ToArray();
            if (targets.Length == 0)
                return null;

            if (attack.Buster)
                foreach (var tank in targets.Where(actor => IsTank(actor.Job)))
                    BusterStarted?.Invoke(tank);

            var boss = new HashSet<ushort>(_entities.Bosses.SelectMany(actor => ReadStatuses(actor.Entity)));
            var share = attack.Shared > 0 ? (double)attack.Shared / targets.Length : 1;
            return targets.Select(target => Roll(target, attack, boss, share)).ToArray();
        }

        private Hit Roll(SimActor target, AttackDamage attack, ICollection<ushort> boss, double share)
        {
            var hit = new Hit { Target = target, Attack = attack };
            if (target.JudgementInvulnerable || target.IsInvulnerable)
                return hit;

            var tank = IsTank(target.Job);
            var raw = (tank ? attack.Tank : attack.Party * (attack.Physical ? 1 : MagicDefence(target.Job))) * share *
                (0.97 + 0.06 * _random.NextDouble());
            var damage = raw * GetTaken(ReadStatuses(target.Entity), boss, attack.Physical);
            // Bot tanks don't show every cooldown they would have, so a buster never takes all of their HP.
            if (tank && attack.Buster && _entities.Party.IndexOf(target) != _self)
                damage = Math.Min(damage, target.Entity.MaxHp * BusterLimit);
            hit.Damage = Absorb(target, (uint)damage);
            return hit;
        }

        /// <summary>One effect block per target, in the order of the packet.</summary>
        internal static (Character Target, List<ActionEffect> Effects)[] CreatePacket(uint actionId, Hit[] hits, IEnumerable<Character> targets)
            => targets.Select(target =>
            {
                var effects = new List<ActionEffect>();
                var hit = Array.Find(hits, item => item.Target.Entity.Identity == target.Identity);
                if (hit != null)
                    PlayerActionRules.AddDamage(effects, actionId, weaponAttackType: 3, amount: hit.Damage);
                return (target, effects);
            }).ToArray();

        /// <summary>HP drops when the animation connects, like in the game.</summary>
        internal void Land(uint actionId, Hit[] hits)
        {
            var timing = GameDataService.Instance.GetActionEffectTiming(actionId);
            for (var i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit.Damage > 0)
                    _entities.Scheduler.ScheduleAfter(timing?.GetDelay(i) ?? DefaultHitDelay, () => Apply(hit.Target, hit.Damage, hit.Attack.Name), "Damage lands");
            }
        }

        private void Apply(SimActor target, uint damage, string attack)
        {
            if (_disposed || !target.IsActive)
                return;
            var hp = target.Entity.Hp;
            if (hp == 0)
                return;
            if (damage < hp)
            {
                target.SetHp(hp - damage);
                PartyDamaged?.Invoke();
                return;
            }

            var name = SimPartyNames.Shown8[_entities.Party.IndexOf(target)];
            var text = FormattableString.Invariant($"{name} died to {attack}. Missing: {damage - hp + 1:N0} HP (had {hp:N0} of {target.Entity.MaxHp:N0}).");
            _deaths.Add(text);
            if (!_keepGoing)
            {
                target.SetHp(1);
                throw new SimMechanicFailedException(text);
            }
            // Nobody stays dead, so that the rest of the mechanic still works.
            _report(text);
            target.SetHp(Math.Max(1, target.Entity.MaxHp / 2));
        }

        #endregion

        private void Poll()
        {
            if (_disposed)
                return;
            _poll = _entities.Scheduler.ScheduleAfter(PollSeconds, Poll, "Healing practice");

            foreach (var actor in _entities.Party.Where(actor => actor.IsActive))
            {
                var percent = (byte)Math.Min(100, GetShieldOn(actor) * 100 / Math.Max(1, actor.Entity.MaxHp));
                if (_shieldBars.TryGetValue(actor, out var shown) && shown == percent)
                    continue;
                _shieldBars[actor] = percent;
                actor.Entity.ActorControl(ActorControlCategory.SetShieldPercent, percent);
            }

            Polled?.Invoke();
        }

        /// <summary>Short result for the chat.</summary>
        internal string Summarize()
            => _deaths.Count == 0 ? "Healing: nobody died. Clean run!" : $"Healing: {_deaths.Count} deaths.";
    }
}
