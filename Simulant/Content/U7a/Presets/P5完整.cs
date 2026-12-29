using Simulant.Content.U7a.EntityDefs;
using Simulant.Content.U7a.ActionDefs;
using Simulant.Content.U7a.Mechanics;
using Simulant.Content.U7a.StatusDefs;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Checks;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using Simulant.Simulation;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System;

namespace Simulant.Content.U7a.Presets
{
    [PhaseSelectionOrder(5.0)]
    internal class P5完整 : U7aPreset
    {
        public override PhaseData Phase => Scene.P5;

        public override string Name => "P5 full phase";
        public override string Author => "阿洛";
        public override DateTime LastUpdated => new DateTime(2026, 11, 23);
        public override string Description => "All of P5: three Fulgent Blades, two Paradise Regained, two Polarizing Strikes, Pandora's Box and Paradise Lost.";

        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            new LabelOption("Uses the options from the single mechanics."),
            Role8Option(),
            new CheckBoxOption(nameof(ClearEnding), "End with a clear", true,
                "Pandora dies during Paradise Lost. Off: plays the whole enrage.")
        };

        private const double TargetableAfterStun = 0.223;
        private const double PullLeadIn = 5.315;
        private const uint Memories = 0x2F;
        private const uint TotemItemId = 44743;
        // 血量曲线以潘多拉可选中为零点，末点为击破前的剩余血量。
        private static readonly SimHpTrack HpTrack = new SimHpTrack(
            (0, Npcs.潘多拉.MaxHp), (10, 46661100), (20, 42925906), (30, 40614513),
            (40, 39321179), (50, 37930947), (60, 36530857), (70, 35022902),
            (80, 32823142), (90, 31289317), (100, 30259842), (110, 28805588),
            (120, 27692164), (130, 25434985), (140, 21876658), (150, 19506802),
            (160, 18052802), (170, 16840709), (180, 15583431), (190, 14141900),
            (200, 11975841), (210, 10572687), (220, 9144724), (230, 7719414),
            (240, 6588630), (250, 4419532), (260, 705151), (262.823, 74100));
        // 机制额外充能与血量曲线共用时间零点。
        private static readonly (double At, uint Units, uint Presentation)[] LimitBreakBonuses =
        {
            (38.299, 1800, 3), (112.301, 2400, 3), (124.394, 600, 3), (151.396, 1800, 3),
            (174.999, 300, 3), (177.966, 300, 3), (180.535, 600, 1), (215.300, 600, 3), (242.275, 1800, 3)
        };
        private bool _clearTransitionActive;

        public bool ClearEnding { get; set; } = true;
        // 开战时立即击倒全队，击倒解除后 0.223 秒潘多拉可选中。
        protected override double StartDelay => 0;
        protected override double OpeningLeadIn => Statuses.击倒.Seconds + TargetableAfterStun;

        protected override int HelperCount => 32;

        protected override SimPosition InitialPartyPosition(int slot) => Spot(Center + new Vector2(0, 14), 0.5f);

        protected override SimActor PrepareBosses()
        {
            var pandora = Scene.PreparePandora(full: true);
            Scene.LockPandoraFacing();
            return pandora;
        }

        protected override void BeforeMainTimeline() => Scene.PreparePandoraParty(Self, openingStun: true);

        protected override SimTimeline BuildExercise()
        {
            var timeline = new SimTimeline();
            timeline.At(0, StartFight, "Pandora targetable, HP replay starts");
            timeline.AtEach(LimitBreakBonuses, bonus => bonus.At,
                bonus => Scene.EntityManager.GainLimitBreak(bonus.Units, bonus.Presentation), _ => "Extra LB gauge");
            timeline.At(1.023, () => ShowDialogue(36, Scene.Pandora), "ShowDialogue Pandora: I'll never stop. As many times as it takes!");
            timeline.At(3.159, 潘多拉普攻.Build(Scene));

            timeline.At(PullLeadIn, CreateSubPreset<P51光尘之剑>().BuildMechanic(1));
            timeline.At(PullLeadIn + 37.149, CreateSubPreset<P52复乐园>().BuildMechanic(1));
            timeline.At(PullLeadIn + 66.071, CreateSubPreset<P53星灵之剑>().BuildMechanic(1));
            timeline.At(PullLeadIn + 94.969, PandorasBox());
            timeline.At(PullLeadIn + 113.150, CreateSubPreset<P51光尘之剑>().BuildMechanic(2));
            timeline.At(PullLeadIn + 154.464, CreateSubPreset<P52复乐园>().BuildMechanic(2));
            timeline.At(PullLeadIn + 178.302, CreateSubPreset<P53星灵之剑>().BuildMechanic(2));
            timeline.At(PullLeadIn + 203.974, CreateSubPreset<P51光尘之剑>().BuildMechanic(3));
            timeline.At(PullLeadIn + 245.343, ParadiseLost());
            return timeline;
        }

        private void StartFight()
        {
            Scene.Pandora.SetTargetable(true);
            Scene.Pandora.FollowTopEnmity = EnmityFollowMode.FacingOnly;
            HpTrack.Play(Scene.Pandora, Origin);
        }

        private SimTimeline PandorasBox()
        {
            var timeline = new SimTimeline();
            timeline.At(0, () =>
            {
                Scene.LockPandoraFacing();
                Scene.Pandora.Cast(Actions.潘多拉魔盒, heading: Scene.PandoraHeading).OnHit(ResolveBox);
            }, "Pandora's Box cast");
            timeline.At(0.889, () => ShowDialogue(34, Scene.Pandora), "ShowDialogue Pandora: This cacophony... My head...");
            timeline.At(4.446, () => Scene.SystemLogMessage(0x2975), "SystemLogMessage System: Transcend your limits to survive!");
            timeline.At(7.930, () => ShowDialogue(38, Scene.Pandora), "ShowDialogue Pandora: Begone from my memories! Every last trace of you!");
            timeline.At(8.222, UseTankLimitBreakIfNeeded, "Bot tank uses LB3 if you are not a tank");
            timeline.At(13.960, () => Scene.PlayMapEffect(Memories, 0x10, 8), "Memories outside the arena go dark");
            timeline.At(18.12, () => Scene.Pandora.FollowTopEnmity = EnmityFollowMode.FacingOnly, "Boss faces top aggro again after Pandora's Box");
            timeline.At(19.072, () => Scene.PlayMapEffect(Memories, 0x20, 1), "Memories outside the arena come back");
            return timeline;

            void ResolveBox(ActionResult _)
            {
                if (!Scene.EntityManager.TankLimitBreakActive)
                    throw new SimMechanicFailedException("Pandora's Box", "You need tank LB3 when it hits");
            }
        }

        private void UseTankLimitBreakIfNeeded()
        {
            if (SimEntityManager.IsTankJob(Scene.Party[Self].Job))
                return;

            var tank = Scene.Party.FirstOrDefault(actor => actor.IsActive && actor.Entity.Hp != 0 && SimEntityManager.IsTankJob(actor.Job));
            if (tank != null)
                Scene.EntityManager.UsePartyLimitBreak(tank, 3);
        }

        protected SimTimeline ParadiseLost()
        {
            const double enrageAt = 21.5;
            var timeline = new SimTimeline();
            timeline.At(0, () => ShowDialogue(48, Scene.Pandora), "ShowDialogue Pandora: Then naught in existence holds meaning!");
            timeline.At(0, StartEnrage, "Paradise Lost casts");
            timeline.At(5.429, () => ShowDialogue(49, Npcs.盖娅), "ShowDialogue Gaia: That's a little melodramatic, don't you think!?");
            timeline.At(10.501, () => ShowDialogue(50, Npcs.琳), "ShowDialogue Ryne: You can weather this! I know you can!");
            timeline.At(12.454, () => Scene.EntityManager.GainLimitBreak(30000, 5), "LB gauge fills up during Paradise Lost");
            if (ClearEnding)
            {
                const double defeatAt = enrageAt - 3;
                const double completeAt = defeatAt + 1.639;
                timeline.At(defeatAt, DefeatPandora, "Pandora falls");
                timeline.At(defeatAt + 0.048, BeginClearScene, "Clear: fade to black");
                timeline.At(defeatAt + 1.069, ShowClearScene, "Hide Pandora, clear weather and music");
                timeline.At(defeatAt + 1.473, Scene.SpawnClearActors, "Ryne and Gaia appear in the north");
                timeline.At(completeAt, () =>
                {
                    FinishClearTransition(30);
                    _clearTransitionActive = false;
                    Complete();
                }, "Clear: fade back in");
                timeline.At(completeAt + 1, () => Scene.Party[Self].ShowItemGain(TotemItemId, 1), "Get the Oracle totem");
                timeline.At(defeatAt + 8.079, () => Scene.Pandora.ActorControl(ActorControlCategory.DeadFadeOut), "Pandora fades out");
                timeline.At(defeatAt + 9.917, () => Scene.Pandora.Despawn(), "Remove Pandora");
            }
            else
                timeline.At(enrageAt + 2.1, () => throw new SimMechanicFailedException("Paradise Lost enrage"), "Enrage ends");
            return timeline;

            void StartEnrage()
            {
                Scene.LockPandoraFacing();
                Scene.NextDummy(Center, Scene.PandoraHeading).Cast(Actions.失乐园_预兆, heading: Scene.PandoraHeading);
                Scene.Pandora.Cast(Actions.失乐园_读条, heading: Scene.PandoraHeading);
            }
        }

        private void DefeatPandora()
        {
            Scene.DefeatBoss(Scene.Pandora, deathAnimation: 0xFFFF, resetTimeline: true);
            for (uint slot = 0x30; slot <= 0x35; slot++)
                Scene.PlayMapEffect(slot, 4, 4);
            Scene.PlayMapEffect(Memories, 8, 4);
        }

        private void BeginClearScene()
        {
            _clearTransitionActive = true;
            StartClearTransition();

            Scene.LogDutyComplete();
        }

        /// <summary>黑屏期间隐藏潘多拉，切换到通关场景的天气和音乐。</summary>
        private void ShowClearScene()
        {
            Scene.Pandora.ActorControl(ActorControlCategory.SetRenderVisibility, 0);
            Scene.Pandora.PlayTimeline(0x49);
            SetEnvironment(Scene.Complete);
        }

        protected virtual void StartClearTransition() => _host.EnvironmentService.FadeScreen(true, 30);
        protected virtual void FinishClearTransition(uint frames) => _host.EnvironmentService.FadeScreen(false, frames);

        protected override void OnStop()
        {
            if (_clearTransitionActive && IsCurrentWorld)
                FinishClearTransition(0);
        }
    }
}
