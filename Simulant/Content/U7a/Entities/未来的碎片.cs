using Simulant.Game;
using Simulant.Simulation.Checks;
using Simulant.Simulation.Runtime;
using System;
using System.Collections.Generic;
using System.Numerics;
using static Simulant.Utils.Maths;

namespace Simulant.Content.U7a.Entities
{
    /// <summary>两个 P4 练习中水晶的受击判定和破坏演出。</summary>
    internal sealed class 未来的碎片
    {
        internal static readonly Vector2 Position = new Vector2(100, 84);
        internal SimActor Actor { get; }
        internal Vector2 Pos => Actor.Pos;
        internal float HitboxRadius => Actor.Entity.HitboxRadius;
        private readonly Action<uint, ushort> _map;
        private readonly Action<string> _logHit;
        private bool _broken;

        internal 未来的碎片(SimActor actor, Action<uint, ushort> map, Action<string> logHit = null)
        {
            Actor = actor;
            _map = map;
            _logHit = logHit;
        }

        /// <summary>在原有范围判定中检查水晶，命中时保留原演出并追加击碎和失败处理。</summary>
        internal AreaCheck Protect(AreaCheck check, int target, int self, Action<MechanicError, CheckResult> report)
        {
            var centerAtResolve = check.CenterAtResolve;
            var rule = check.Rule;
            var failed = check.Failed;
            var hit = false;
            check.CenterAtResolve = CheckCrystal;
            check.Rule = IncludeCrystalFailure;
            check.Visual += BreakIfHit;
            check.Failed = ReportFailure;
            return check;

            Vector2 CheckCrystal(PartySnapshot snapshot)
            {
                var center = centerAtResolve?.Invoke(snapshot) ?? check.Center;
                var crystalPosition = Pos;
                var radius = HitboxRadius;
                hit = !_broken && check.Area.IntersectsCircle(crystalPosition, radius, center, check.Heading);
                if (hit)
                {
                    check.FailureSeverity = MechanicFailureSeverity.Fatal;
                    _logHit?.Invoke(FormattableString.Invariant($"{check.Name} crystal check: hit centre ({center.X:0.000}, {center.Y:0.000}), crystal ({crystalPosition.X:0.000}, {crystalPosition.Y:0.000}), crystal radius {radius:0.000} yalms, distance {Distance(center, crystalPosition):0.000} yalms."));
                }
                return center;
            }

            string IncludeCrystalFailure(IReadOnlyList<PartyMemberSnapshot> members)
            {
                var reason = rule?.Invoke(members);
                return hit ? (reason == null ? "" : reason + ". ") + "The marked player's hit broke the north crystal" : reason;
            }

            void BreakIfHit(CheckResult result)
            {
                if (hit)
                    Break();
            }

            void ReportFailure(CheckResult result)
            {
                if (hit)
                    report(MechanicError.Rule(check.Name, new[] { target }, result.Reason)
                        .WithAttribution(target == self ? new[] { self } : Array.Empty<int>(), "your marked hit reached the north crystal"), result);
                else
                    failed?.Invoke(result);
            }
        }

        private void Break()
        {
            if (_broken)
                return;
            _broken = true;
            Actor.StopCasting();
            Actor.Entity.SetNetworkVitals(0);
            Actor.ActorControl(ActorControlCategory.DeathAnimation);
            Actor.ActorControl(ActorControlCategory.SetStatus, 2);
            _map(0x2E, 0x10);
        }
    }
}
