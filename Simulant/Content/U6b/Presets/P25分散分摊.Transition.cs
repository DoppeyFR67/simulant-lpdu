using Simulant.Content.U6b.ActionDefs;
using Simulant.Content.U6b.Mechanics;
using Simulant.Game;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Numerics;
using static Simulant.Content.U6b.Scene;

namespace Simulant.Content.U6b.Presets
{
    internal sealed partial class P25分散分摊
    {
        /// <summary>F 液化，双子回中合体。P3 在首轮波动炮前生成，六手结束后才可选中。</summary>
        private void BuildTransition(SimTimeline timeline)
        {
            var male = Scene.OmegaF2M;
            var female = Scene.OmegaM2F;
            timeline.At(1.5, () => Scene.NextDummy(female.Pos).Execute(Actions.变形演出3), "F liquid effect");
            timeline.At(1.7, () => OmegaMF.Liquid(female, false), "F turns liquid");
            timeline.At(2.1, () => female.Execute(Actions.变形演出5), "F liquid motion");
            timeline.At(2.7, () => female.SetModelState(11), "F liquid idle");
            timeline.At(6.3, () => Scene.EntityManager.BattleTalk(7666, 35805, 5000), "Twins merge dialogue");
            timeline.At(6.4, Scene.SpawnP3Omega, "Spawn untargetable Omega");
            timeline.At(9.3, () => Scene.PlayMapEffect(1, 0x20), "Optical unit folds in");
            timeline.At(9.35, () => male.ExecuteAt(Actions.双子合体M, new Vector3(Center, 0), hits: Array.Empty<SimActor>()), "M to the middle");
            timeline.At(9.35, () => female.ExecuteAt(Actions.双子合体F, new Vector3(Center, 0), hits: new[] { female }), "F to the middle");
            timeline.At(10, () => female.ActorMove(new Vector3(Center, 0), 0, 0), "F lands");
            timeline.At(10.4, () => FadeTwin(male), "M vanishes");
            timeline.At(12.3, ChangeMusic, "P3 music");
            timeline.At(12.4, () => female.Execute(Actions.双子融合), "Twins merge");
            timeline.At(13.05, () => female.SetModelState(27), "Switch to merged form");
            timeline.At(15.45, () => Scene.OmegaP34.Execute(Actions.欧米茄登场), "Omega appears");
            timeline.At(15.45, () => FadeTwin(female), "F vanishes");
            timeline.At(18.35, ChangeArena, "P3 arena");
            timeline.At(20.4, () => Scene.PlayMapEffect(1, 0x400, 4), "Optical unit vanishes");
            timeline.At(21.4, () => SetWeather(Scene.P3.Weather, 0.1f), "P3 weather");
            timeline.At(26.45, () => Scene.EntityManager.BattleTalk(7636, 35808, 6000), "Omega dialogue");
        }

        private static void FadeTwin(SimActor actor)
        {
            actor.ActorControl(ActorControlCategory.ActorVisualControl, actor.Id, 1, 0, 100);
            actor.Despawn(2);
        }

        private void ChangeMusic()
        {
            SetBgm(Scene.P3.BGM);
            Scene.EntityManager.LogDirector(DirectorCommand.SetBaseBgm, Scene.P3.BGM);
            Scene.EntityManager.BattleTalk(7666, 35806, 5000);
        }

        private void ChangeArena()
        {
            Scene.PlayMapEffect(0x0B, 2, 4);
            Scene.PlayMapEffect(0x0A, 8);
            Scene.EntityManager.BattleTalk(7666, 35807, 5000);
        }
    }
}
