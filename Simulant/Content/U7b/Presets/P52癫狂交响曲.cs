using Simulant.Content.U7b.ActionDefs;
using Simulant.Content.U7b.StatusDefs;
using Simulant.Core;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Simulation;
using Simulant.Simulation.Checks;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using static Simulant.Utils.Maths;

namespace Simulant.Content.U7b.Presets
{
    [PhaseSelectionOrder(5.2)]
    internal sealed class P52癫狂交响曲 : U7bPreset
    {
        public override string Name => "P5-2 Maddening Orchestra";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 12, 23);
        public override string Description => "The Holy tank takes top aggro and needs invuln for the last Chaotic Holy and Flare Diffusion. Fell Forces can be shared by both tanks or taken by the main tank with invuln.";
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            Role8Option(),
            Choice(nameof(Spread八方), "8-way spots", OrchestraSpread.正八方,
                (OrchestraSpread.正八方, "Straight, like P1 fog in FRU"),
                (OrchestraSpread.斜八方, "Tilted 22.5°, like P1 spread in TOP")),
            Choice(nameof(InvulnerableTank), "Tank with invuln (2nd aggro)", Role8.MT,
                (Role8.MT, "T1"),
                (Role8.ST, "T2"))
        };

        public OrchestraSpread Spread八方 { get; set; }
        public Role8 InvulnerableTank { get; set; } = Role8.ST;

        protected override double StartDelay => 4;
        protected override int InitialMainTank => InvulnerableTank == Role8.MT ? 1 : 0;
        protected override SimPosition InitialPartyPosition(int slot) => SimPosition.Ellipse(Center, 10);

        protected override int HelperCount => 5;

        protected override void LoadSubPresetOptions(PresetConfiguration options)
            => Spread八方 = options.Read(nameof(Spread八方), OrchestraSpread.正八方);

        protected override SimTimeline BuildExercise()
        {
            var tank = (int)InvulnerableTank - 1;
            var timeline = BuildMechanic(tank);
            timeline.At(22, Complete, "Maddening Orchestra ends");
            return timeline;
        }

        private static readonly int[] 正八方Dir16s = { 0, 14, 4, 8, 6, 10, 2, 12 };
        private static readonly int[] 斜八方Dir16s = { 1, 15, 5, 11, 7, 9, 3, 13 };

        internal SimTimeline BuildMechanic(int invulnerableTank, bool secondOrchestra = false, double magicAt = 13.16)
        {
            var timeline = new SimTimeline();
            var firstHoly = AllSlots.Skip(2).OrderBy(_ => Random.Next()).Take(3).ToArray();
            var secondHoly = AllSlots.Skip(2).Except(firstHoly).ToArray();
            var holy = invulnerableTank;
            var flare = 1 - holy;
            timeline.At(0, () =>
            {
                Scene.Kefka.Cast(Actions.癫狂交响曲_读条);
                if (!secondOrchestra)
                {
                    Scene.Kefka.NpcYell(19496);
                    Scene.Kefka.PlayVoice(8206501);
                }

                MoveAll(slot => SpreadArea(slot, slot < 2 ? 9 : 8.5),
                    Actions.癫狂交响曲_读条.CastTime - 2, 5.95, urgent: true);
            }, "Maddening Orchestra cast, 8-way spread");
            timeline.At(5.89, ResolveFirstHoly, "Flares and three Holy spreads hit");
            timeline.At(6.04, MoveForSecondHoly, "Tanks group up, first Holy players back off, the other three bait");
            timeline.At(6.49, () =>
            {
                Scene.Party[flare].SetStatus(Statuses.顺手加个核爆.OnExpire(ResolveFlare));
                Scene.Party[holy].SetStatus(Statuses.顺手加个神圣.OnExpire(ResolveHoly));
            }, "Flare and Holy debuffs");
            timeline.At(8.16, () => Scene.Kefka.Execute(Actions.癫狂交响曲_起手), "Maddening Orchestra follow-up motion");
            timeline.At(9.06, ResolveSecondHoly, "Chaotic Flare and Holy on the three closest players");
            timeline.At(9.15, SwapTanks, "Flare tank to the edge, Holy tank takes aggro, group away from the flare");
            timeline.At(11.25, () =>
            {
                if (holy != Self)
                    Scene.Party[holy].UseInvulnerability();
            }, "Holy bot tank uses invuln");

            var hits = secondOrchestra ? new[] { 4.00, 7.13, 10.26 } : new[] { 4.00, 7.13 };
            var magic = BuildMagic(MagicStart, hits);
            if (secondOrchestra)
                magic.At(hits[1] + 0.10, () => Move(flare, MagicPosition(flare), hits[2] - 0.12, hits[2] + 0.10, urgent: true),
                    "Flare tank returns north to share the third Fell Forces");
            timeline.At(magicAt, magic);
            return timeline;

            // 第一轮点名时才按仇恨确定核爆坦。前两击由神圣坦开无敌单吃，核爆坦在西北（MT）或东北（ST）等候。
            SimPosition MagicStart(int slot)
                => slot == flare ? SimPosition.Ellipse(Center + PolarDir8(9, slot == 0 ? 1 : -1), 1.5f) : MagicPosition(slot);

            void ResolveFirstHoly()
            {
                var enmity = Scene.Kefka.GetPartyEnmityOrder();
                if (enmity.Length >= 2)
                {
                    flare = Scene.Party.IndexOf(enmity[0]);
                    holy = Scene.Party.IndexOf(enmity[1]);
                }
                foreach (var slot in new[] { flare, holy }.Concat(firstHoly))
                {
                    var name = slot < 2 ? "Maddening Orchestra / Flare" : "Maddening Orchestra / Holy 1";
                    var action = slot == flare || slot == holy ? Actions.核爆 : Actions.神圣;
                    Scene.Run(Targeted(name, action, slot));
                }
            }

            void MoveForSecondHoly()
            {
                // 引导点距场中 8 米，相邻两人各浮动 0.5 米后仍相距超过 5 米。
                var arrival = (7.5, 8.6);
                foreach (var slot in Tanks)
                    Move(slot, SimPosition.Ellipse(Center + PolarDir4(9.5, 0), 0.5f), arrival, 9.12);
                foreach (var slot in secondHoly)
                    Move(slot, SpreadArea(slot, 8), arrival, 9.12);
                foreach (var slot in firstHoly)
                {
                    // 正八方 D3 退到正西引导点外侧。
                    var area = Spread八方 == OrchestraSpread.正八方 && slot == (int)Role8.D3 - 1
                        ? SimPosition.Ellipse(Center + PolarDir4(14.5, 1), 0.5f) : SpreadArea(slot, 14.5);
                    Move(slot, area, arrival, 9.12);
                }
            }

            void ResolveSecondHoly()
            {
                var closest = Scene.Snapshot().Nearest(Scene.Kefka.Pos, 3).Select(member => member.Slot).ToArray();
                Scene.Run(Targeted("Maddening Orchestra / Chaotic Flare", Actions.混沌核爆_分摊, flare, Tanks));
                foreach (var slot in closest)
                    Scene.Run(Targeted("Maddening Orchestra / Holy 2", Actions.神圣, slot));

                if (!closest.OrderBy(slot => slot).SequenceEqual(secondHoly.OrderBy(slot => slot)))
                {
                    Fail(MechanicError.Fixed("Maddening Orchestra / Holy 2 bait", secondHoly, closest,
                        "It hits the three players closest to Kefka. Players who took the first Holy should back off"));
                }
            }

            void SwapTanks()
            {
                // 神圣坦接一仇并开无敌单吃神圣，核爆坦独自去场边。
                if (holy != Self)
                    Scene.Party[holy].Provoke(Scene.Kefka);
                Move(flare, SimPosition.Ellipse(Center + PolarDir4(18.7, 0), 0.5f), 12.20, 12.7, urgent: true);
                Move(holy, SimPosition.Ellipse(Center + PolarDir4(8, 0), 0.5f), 12.20, 12.7, urgent: true);
                var south = SimPosition.AnnularSector(Center, Scene.Kefka.Entity.HitboxRadius + 1.5f, 2.Dir4ToRad(), 1.5f, 15.Deg());
                for (var slot = 2; slot < 8; slot++)
                    Move(slot, south, (10.7, 12.0), 12.7);
            }

            void ResolveFlare(SimActor holder)
            {
                // 神圣坦可以被核爆扩散波及。
                Scene.Run(Targeted("Maddening Orchestra / Flare Diffusion", Actions.核爆扩散, Scene.Party.IndexOf(holder), optional: new[] { holy }));
            }

            void ResolveHoly(SimActor holder)
            {
                var slot = Scene.Party.IndexOf(holder);
                var solo = new[] { slot };
                var holyCheck = Targeted("Maddening Orchestra / Chaotic Holy", Actions.混沌神圣_分摊, slot, solo);
                var invulnerable = false;
                holyCheck.Rule = CheckHoly;
                holyCheck.Failed = ReportHoly;
                Scene.Run(holyCheck);

                string CheckHoly(IReadOnlyList<PartyMemberSnapshot> players)
                {
                    invulnerable = holder.JudgementInvulnerable;
                    return invulnerable ? AreaCheck.CheckPartyAssignment(players, solo)
                        : $"{Roles[slot]} had no invuln up for Chaotic Holy. The Holy tank should take it alone with invuln";
                }

                void ReportHoly(CheckResult result)
                {
                    var error = result.DescribeFailure(holyCheck.Name, solo, slot);
                    if (!invulnerable)
                        error.WithAttribution(solo, "you had no invuln up for Chaotic Holy");
                    Report(error, result);
                }
            }
        }

        private SimPosition SpreadArea(int slot, double radius)
        {
            var dir16 = (Spread八方 == OrchestraSpread.正八方 ? 正八方Dir16s : 斜八方Dir16s)[slot];
            return SimPosition.Ellipse(Center + PolarDir16(radius, dir16), 0.5f);
        }
    }

    internal enum OrchestraSpread
    {
        正八方,
        斜八方
    }
}
