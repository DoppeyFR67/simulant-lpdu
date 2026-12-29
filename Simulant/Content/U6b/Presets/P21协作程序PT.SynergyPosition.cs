using Simulant.Content.U6b.ActionDefs;
using Simulant.Content.U6b.Mechanics;
using Simulant.Game.FFCS.Client.Game.UI;
using Simulant.Simulation;
using Simulant.Simulation.Checks;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Runtime;
using System;
using System.Linq;
using System.Numerics;
using static Simulant.Content.U6b.Scene;
using static Simulant.Utils.Maths;

namespace Simulant.Content.U6b.Presets
{
    internal sealed partial class P21协作程序PT
    {
        // 图案编号从 01A0 到 01A3 依次为○△□×，从北到南的排位为○×△□（数据源：宝宝椅触发器）。
        private static readonly int[] RowByIcon = { 2, 3, 1, 0 };
        private static readonly MarkerType[] SynergyMarks =
        {
            MarkerType.Attack1, MarkerType.Attack2, MarkerType.Attack3, MarkerType.Attack4,
            MarkerType.Bind1, MarkerType.Bind2, MarkerType.Bind3, MarkerType.Square
        };

        // 每行按高低优先级保存同一对。聚光灯换位只交换一对中的两人，不改变配对。
        private int[] _synergyOrder;
        private int[] _spotlights;

        private bool IsPartner(int index) => _synergyOrder[index ^ 1] == Self;

        /// <summary>独立抽四对索尼线与两名聚光灯目标。聚光灯也可能同时点到同一对的两端。</summary>
        private void DrawSynergy()
        {
            var priority = AllSlots.OrderBy(slot => Priority[slot]).ToArray();
            var rows = AssignmentRandom.EqualDraw(new[] { 0, 0, 1, 1, 2, 2, 3, 3 }, Random, Self,
                equalGroupPriority: EqualGroups ? priority : null);
            _synergyOrder = priority.OrderBy(slot => rows[slot]).ToArray();
            _spotlights = Random.Shuffled(AllSlots).Take(2).ToArray();
        }

        /// <summary>双子各在场中东西 3 米处。同侧队员距本体最多 7.84 米，对侧至少 8.29 米，防御程序不会串组。</summary>
        internal static SimPosition TwinPosition(int slot, int westTank = 0)
        {
            // LPDU: H1 M1 R1 west, H2 M2 R2 east. 双坦在各自本体北侧，与南侧人群至少相距 6 米，避开半径 5 米的太阳射线。
            var west = slot == westTank || slot == 2 || slot == 4 || slot == 6;
            return SimPosition.Ellipse(Center + new Vector2(west ? -6 : 6, slot < 2 ? -5 : 5), 2);
        }

        /// <summary>在场中偏南 3 米处横排，优先级高的在西侧。每人东西宽 1.6 米、南北长 3 米，相邻区域间隔 0.4 米。</summary>
        private SimPosition SynergyQueue(int slot)
        {
            var rank = Priority[slot] - '1';
            if (Priority != PrioLpduSynergy)
                return SimPosition.Rectangle(new Vector2(93 + 2 * rank, 103), halfLength: 1.5f, halfWidth: 0.8f);
            // LPDU: two columns, each T H M R from north to south.
            var west = rank < 4;
            return SimPosition.Ellipse(Center + new Vector2(west ? -6 : 6, -4.5f + 3 * (west ? rank : 7 - rank)), 0.7f);
        }

        private void LinkSynergyPairs()
        {
            for (var icon = 0; icon < 4; icon++)
            {
                var index = 2 * RowByIcon[icon] + Random.Next(2);
                var first = Scene.Party[_synergyOrder[index]];
                var second = Scene.Party[_synergyOrder[index ^ 1]];
                Sony.Link(this, first, second, icon, Far, 27);
            }
            if (AutoMarkByPriority)
                Scene.MarkParty(Enumerable.Range(0, _synergyOrder.Length).Select(SynergyMark).ToArray());
        }

        // 眼睛为北，远线右列上下颠倒，使同组两人隔场相对。
        private int SpreadRow(int index) => Far && index % 2 == 1 ? 3 - index / 2 : index / 2;

        private (SimActor Target, MarkerType Marker) SynergyMark(int index)
            => (Scene.Party[_synergyOrder[index]], SynergyMarks[index % 2 * 4 + SpreadRow(index)]);

        /// <summary>
        /// Omega-F is north. Blades: stay in the lane through the middle. Staff: next to the cross.
        /// LPDU: each group keeps to its own side, the one it also has at the eye. Shield: close to Omega-M, sword: away from it.
        /// </summary>
        private void DodgeSynergyClones()
        {
            for (var index = 0; index < 8; index++)
            {
                var group = PolarDir(1, _eyeDir8 + (index % 2 == 0 ? 2 : -2), 8);
                var side = Vector2.Dot(group, PolarDir(1, _femaleDirN8 - 2, -8)) > 0 ? 1 : -1;
                var local = Sword
                    ? new Vector2(side * 1.5f, Shield ? 4 : -4)
                    : Shield ? new Vector2(side * 6.8f, 5.5f) : new Vector2(side * 8, 0);
                var point = Center + local.RotateDir(_femaleDirN8 + 0.5, 8);
                Move(_synergyOrder[index], SimPosition.Ellipse(point, 1.3f), (10.45, 12.9), 13.6);
            }
        }

        /// <summary>中线横向浮动 1.4 米、纵向浮动 1.1 米。相邻两行至少相隔 7.1 米，配对间距为 20.2～25.9 米。</summary>
        private SimPosition SpreadPosition(int index)
        {
            var side = index % 2 == 0 ? -1 : 1;
            var row = SpreadRow(index) - 1.5;
            if (!Far)
            {
                var offset = new Vector2(side * 11.5f, (float)(row * 9.3));
                return SimPosition.Rectangle(Center + offset.RotateDir(_eyeDir8, 8), 1.4f, 1.1f, (_eyeDir8 - 2).Dir8ToRad());
            }

            // 搭档按标准 40° 行距固定在 16.8 米处，正对时本机须超过 18.2 米。
            // 其余人取 37° 行距、半径 18～19.8 米，浮动后相邻两行至少相隔 23°。
            var partner = IsPartner(index);
            var step = partner ? 40 : 37;
            var heading = (_eyeDir8 - side * 2).Dir8ToRad() - side * (row * step).Deg();
            return partner
                ? Center + Polar(16.8, heading)
                : SimPosition.AnnularSector(Center, 18.9f, heading, 0.9f, 7.Deg());
        }

        private void SpreadForEye()
        {
            for (var index = 0; index < 8; index++)
                Move(_synergyOrder[index], SpreadPosition(index), (16.75, 18.75), 20.75);
        }

        /// <summary>Tells you which way your symbol spot was, looking at the eye.</summary>
        private MechanicError AdviseSpread(int pair, MechanicError error)
        {
            var index = Array.IndexOf(_synergyOrder, Self);
            var position = Scene.Party[Self].JudgementPosition;
            var off = SpreadPosition(index).Midpoint() - position;
            // Mid: your partner mirrors you, so half of the 20 to 26 yalms is yours. Far: your partner has a fixed spot.
            var half = Vector2.Dot(position - Center, PolarDir(1, _eyeDir8 + (index % 2 == 0 ? 2 : -2), 8));
            var fine = Far ? Distance(position, SpreadPosition(index ^ 1).Midpoint()) > 35.2f : half > 10.2f && half < 12.8f;
            if (fine && off.Length() < 5)
                return error.WithDetail("your spot was fine, so your partner was off. Bots mirror you, so stand still for the last 2 seconds");
            if (Far && off.Length() < 2.5f)
                return error.WithAttribution(new[] { Self }, $"right spot, but you were only {(position - Center).Length():0.0}y from the middle. Far needs you almost at the wall, 19y out");

            var side = index % 2 == 0 ? "LEFT" : "RIGHT";
            var closer = Vector2.Dot(off, PolarDir(1, _eyeDir8, 8));
            var right = Vector2.Dot(off, PolarDir(1, _eyeDir8 - 2, 8));
            return error.WithAttribution(new[] { Self }, $"you were {off.Length():0}y off your spot. It was on the {side} side, row {SpreadRow(index) + 1} of 4 from the eye. " +
                "Looking at the eye, go " + Steps((closer, "closer to the eye", "away from the eye"), (right, "right", "left")));
        }

        /// <summary>Tells you where your stack was. The swap is already in the order.</summary>
        private MechanicError AdviseStack(int pair, MechanicError error)
        {
            var left = Array.IndexOf(_synergyOrder, Self) % 2 == 0;
            var direction = PolarDir(1, _maleDir8 + (left ? 2 : Far ? -2 : 4), 8);
            var position = Scene.Party[Self].JudgementPosition - Center;
            var partner = Scene.Party[_synergyOrder[Array.IndexOf(_synergyOrder, Self) ^ 1]].JudgementPosition - Center;
            var where = left ? "LEFT of it" : Far ? "RIGHT of it" : "OPPOSITE of it";
            // Closer to another gap than to yours.
            if (position.Length() > 1 && Vector2.Dot(Vector2.Normalize(position), direction) < 0.7f)
                return error.WithAttribution(new[] { Self }, $"wrong stack. Looking at the middle one of the three Omega-M, yours was {where}. If both stack markers are on one side, the one further from the eye swaps with their partner");
            // Where your partner stands if they mirror you exactly.
            var mirrored = Far ? -position : Vector2.Reflect(position, PolarDir(1, _maleDir8 + 1, 8));
            var distance = Distance(position, mirrored);
            if (Far ? distance > 36 : distance > 21 && distance < 25)
                return error.WithDetail($"your spot was fine. Your partner was {partner.Length():0}y from the middle");
            var off = direction * (Far ? 19 : 16.5f) - position;
            return error.WithAttribution(new[] { Self }, $"right stack, wrong spot. After the knockback you were {position.Length():0}y from the middle. Looking at the middle one of the three Omega-M, go " +
                Steps((Vector2.Dot(off, PolarDir(1, _maleDir8, 8)), "towards it", "away from it"), (Vector2.Dot(off, PolarDir(1, _maleDir8 - 2, 8)), "right", "left")));
        }

        private static string Steps(params (float Amount, string Plus, string Minus)[] steps)
            => string.Join(" and ", steps.Where(step => Math.Abs(step.Amount) >= 0.5f).Select(step => $"{Math.Abs(step.Amount):0}y {(step.Amount > 0 ? step.Plus : step.Minus)}"));

        /// <summary>烈炎前两秒，中线搭档沿眼睛轴镜像跟随本机。两人到轴的垂距各须在 10～13 米内。</summary>
        private void MirrorPartnerForEye()
        {
            for (var index = 0; index < 8; index++)
            {
                if (!IsPartner(index))
                    continue;

                var player = Scene.Party[Self];
                var normal = PolarDir(1, _eyeDir8 - 2, 8);
                var partner = Scene.Party[_synergyOrder[index]];
                partner.FollowForMechanic(() => Center + Vector2.Reflect(player.Pos - Center, normal), TimelineOrigin + 19.9);
                return;
            }
        }

        private void ResolveFlames()
        {
            foreach (var slot in _synergyOrder)
            {
                var check = new AreaCheck("Omega Flames (spread)", Actions.欧米茄烈炎, slot);
                Scene.Run(check.RequireSlots(slot).ReportTo(this, slot).FromDummy(Scene, Scene.Party[slot], Center));
            }
        }

        /// <summary>同侧双分摊时，从眼睛看更靠南的目标和搭档互换。中线第二组向本体 M 对侧击退，远线第二组向右。</summary>
        private void AssignSpotlights()
        {
            foreach (var slot in _spotlights)
                Icon(slot, 0x64);

            var first = Array.IndexOf(_synergyOrder, _spotlights[0]);
            var second = Array.IndexOf(_synergyOrder, _spotlights[1]);
            if (first % 2 == second % 2)
            {
                var swap = SpreadRow(first) > SpreadRow(second) ? first : second;
                (_synergyOrder[swap], _synergyOrder[swap ^ 1]) = (_synergyOrder[swap ^ 1], _synergyOrder[swap]);
                if (AutoMarkByPriority)
                    Scene.MarkParty(SynergyMark(swap), SynergyMark(swap ^ 1));
            }

            for (var index = 0; index < 8; index++)
            {
                var dir8 = _maleDir8 + (index % 2 == 0 ? 2 : Far ? -2 : 4);
                var spot = SimPosition.Ellipse(Center + PolarDir(4, dir8, 8), 1.5f);
                Move(_synergyOrder[index], spot, (23.45, 26.7), 31.75);
            }
        }

        /// <summary>击退时排入跟随，落地后同组跟随本机，另一组跟随本机在分摊方向上的镜像。</summary>
        private void FollowForSpotlights()
        {
            var player = Scene.Party[Self];
            var side = Array.IndexOf(_synergyOrder, Self) % 2;

            // 本体和四个分身从击退到剑击结算都在原位。
            var swords = _men.Append(Scene.OmegaF2M).Select(actor => actor.Pos).ToArray();
            var slash = Actions.剑击.Area;
            var slashRadius = Actions.剑击.Row.EffectRange;

            // 中线两组方向为 M 的 +2 和 +4，关于 +3 方向对称。远线两组隔场相对。
            var normal = PolarDir(1, _maleDir8 + 1, 8);
            for (var index = 0; index < _synergyOrder.Length; index++)
            {
                var slot = _synergyOrder[index];
                if (slot == Self)
                    continue;

                var sameSide = index % 2 == side;
                var offset = SimPosition.Ellipse(Vector2.Zero, 1).Sample(MovementRandom);
                Scene.Party[slot].FollowForMechanic(Target, TimelineOrigin + 31.75);

                SimPosition Target()
                {
                    var position = player.Pos;
                    var source = position - Center;
                    if (!sameSide)
                        source = Far ? -source : Vector2.Reflect(source, normal);

                    // 本机进剑时保留错误站位，七人沿原偏移方向缩到半径 0.5 米，仍避开电网。
                    foreach (var sword in swords)
                    {
                        if (!slash.Contains(position, sword, 0))
                            continue;
                        (Center + source + offset * 0.5f).MoveTowards(Center, SpotlightFenceLimit, out var target);
                        return target;
                    }

                    return AvoidSpotlightSlashes(Center + source, offset, swords, slashRadius);
                }
            }
        }

        private const float SpotlightFenceLimit = 19.95f;

        /// <summary>只修正会碰到剑击或电网的跟随点，不按连线长度调整位置。</summary>
        private static Vector2 AvoidSpotlightSlashes(Vector2 origin, Vector2 offset, Vector2[] swords, float radius)
        {
            (origin + offset).MoveTowards(Center, SpotlightFenceLimit, out var target);

            // 从剑圈向外推 5 厘米可能碰到电网或相邻剑圈。交界处交替修正，直到留足到位误差。
            // 若本机跑错方向，镜像点周围 1 米内可能无解，限制修正次数以免阻塞跟随。
            for (var pass = 0; pass < 12; pass++)
            {
                var moved = false;
                foreach (var sword in swords)
                {
                    if (Distance(target, sword) >= radius + SimMovementController.NetworkArrivalTolerance)
                        continue;
                    sword.MoveTowards(target, radius + 0.05f, out _, out var outside);
                    outside.MoveTowards(origin, 1, out var point);
                    point.MoveTowards(Center, SpotlightFenceLimit, out target);
                    moved = true;
                }
                if (!moved)
                    break;
            }
            return target;
        }

        private void ResolveSpotlights()
        {
            foreach (var slot in _spotlights)
            {
                var side = Array.IndexOf(_synergyOrder, slot) % 2;
                var expected = _synergyOrder.Where((_, index) => index % 2 == side).ToArray();
                var check = new AreaCheck("Spotlight (stack)", Actions.聚光灯, slot);
                Scene.Run(check.RequireSlots(expected).ReportTo(this, slot).FromDummy(Scene, Scene.Party[slot], Center));
            }
        }
    }
}
