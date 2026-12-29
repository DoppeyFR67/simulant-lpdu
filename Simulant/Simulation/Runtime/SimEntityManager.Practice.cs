using Simulant.Core.Entity;
using System;
using System.Collections.Generic;
using System.Linq;
using ActionEffect = Simulant.Game.FFCS.Client.Game.Character.ActionEffectHandler.Effect;

namespace Simulant.Simulation.Runtime
{
    public sealed partial class SimEntityManager
    {
        /// <summary>Real damage and healing for this fight, or null.</summary>
        internal HealingPractice Practice { get; set; }

        /// <summary>Everything the party currently has aggro on.</summary>
        internal IReadOnlyList<SimActor> Bosses
        {
            get
            {
                lock (_gate)
                    return _partyEnmity.Keys.Where(boss => boss.IsActive).ToArray();
            }
        }

        /// <summary>Records how much a shield takes, right after its status was applied. A weaker one does not replace a stronger one.</summary>
        private void SetShieldAmount(ActionStatus status)
        {
            var owned = _statuses.FirstOrDefault(item => item.BreaksOnDamage && item.StatusId == status.Id &&
                item.Actor.Identity == status.Target.Entity.Identity && item.Source?.Identity == status.Source.Entity.Identity);
            if (owned != null)
                owned.Shield = Math.Max(owned.Shield, HealingPractice.GetShield(status.Id, status.Target.Entity.MaxHp, status.Shield));
        }

        /// <summary>Uses up shields, the ones that run out first go first. Returns the damage that is left.</summary>
        internal uint AbsorbDamage(Character target, uint damage)
        {
            lock (_gate)
            {
                foreach (var shield in _statuses.Where(status => status.BreaksOnDamage && status.Shield > 0 &&
                    status.Actor.Identity == target.Identity).OrderBy(status => status.ExpiresAt).ToArray())
                {
                    if (damage == 0)
                        break;
                    if (!IsStatusActive(shield))
                        continue;
                    var used = Math.Min(damage, shield.Shield);
                    shield.Shield -= used;
                    damage -= used;
                    if (shield.Shield == 0)
                        BreakShields(target, shield.StatusId);
                }
                return damage;
            }
        }

        /// <summary>Gives a status at once. A shield without a size uses the usual one for its status.</summary>
        internal void GiveStatus(SimActor source, SimActor target, ushort status, float seconds, bool isShield = false, uint shield = 0)
        {
            lock (_gate)
            {
                if (_acceptingEntities && source.IsActive && target.IsActive && target.Entity.Hp != 0)
                    ApplyActionStatusCore(new ActionStatus
                    {
                        Source = source,
                        Target = target,
                        Id = status,
                        Seconds = seconds,
                        BreaksOnDamage = isShield,
                        Shield = shield
                    });
            }
        }

        /// <summary>Only the animation of a bot's action.</summary>
        internal void PlayBotAction(SimActor actor, uint action)
        {
            if (actor.IsActive && !actor.Entity.AreActionsLocked())
                ResolveAction(actor.Entity, null, actor.Entity, action, Array.Empty<ActionEffect>());
        }

        internal ulong GetShieldOn(Character target)
        {
            lock (_gate)
                return _statuses.Where(status => status.BreaksOnDamage && status.Actor.Identity == target.Identity && IsStatusActive(status))
                    .Aggregate(0UL, (sum, status) => sum + status.Shield);
        }

        /// <summary>Size of one shield in the numbers of the kits, for Deployment Tactics.</summary>
        internal ushort GetKitShield(Character target, ushort statusId)
        {
            lock (_gate)
            {
                var shield = _statuses.FirstOrDefault(status => status.StatusId == statusId && status.Actor.Identity == target.Identity)?.Shield ?? 0;
                return (ushort)Math.Min(ushort.MaxValue, HealingPractice.Unscaled(shield));
            }
        }
    }
}
