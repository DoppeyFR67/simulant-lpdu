using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Game.Data;
using Simulant.Game.FFCS.Client.Game.Event;
using System;
using System.Diagnostics;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;

namespace Simulant.Core.Zone
{
    internal sealed partial class ZoneService
    {
        internal bool IsApplyingPhase => _phaseApplication.IsPending;

        public Task<bool> EnterPhase(PhaseData phaseData) => PreparePhase(phaseData, applyMapEffects: true);

        internal async Task<bool> PreparePhase(PhaseData phaseData, bool applyMapEffects)
        {
            try
            {
                if (!IsInSimulatedTerritory)
                    throw new InvalidOperationException("You are not in a sim zone, so the phase cannot be loaded.");

                var openingEntrance = _openingEntrance;
                var applied = await ApplyPhaseData(phaseData, applyMapEffects);
                await openingEntrance;
                return applied;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            catch (Exception ex)
            {
                _host.LogError("Could not load the phase: " + ex.ToString());
                return false;
            }
        }

        private Task<bool> ApplyPhaseData(PhaseData phaseData, bool applyMapEffects)
        {
            int worldVersion;
            uint territoryId;
            Vector3? spawn;
            bool placeBeforeReady;
            GreenScreenStage greenScreen;

            lock (_stateGate)
            {
                territoryId = _simulatedTerritoryId ?? throw new OperationCanceledException();
                worldVersion = _worldVersion;
                greenScreen = territoryId == GreenScreenStage.TerritoryId ? _greenScreen : null;
                var recommended = _spawnData?.Recommended;
                var phaseSpawn = phaseData.Spawn;
                spawn = phaseSpawn ?? (greenScreen != null ? TerritorySpawnData.GreenScreenPosition : recommended?.Position);
                placeBeforeReady = greenScreen == null && (phaseSpawn.HasValue || recommended?.Circle != null);
            }

            var useDefaults = phaseData == PhaseData.TerritoryDefaults && greenScreen == null;
            var defaults = useDefaults ? TerritoryEnvironmentData.ReadDefaults(GameDataService.Instance, territoryId) : default;
            var weather = useDefaults ? defaults.Weather : phaseData.Weather;
            var bgm = useDefaults ? defaults.Bgm : phaseData.BGM;
            var mapEffectFlags = phaseData.MapEffectFlags;
            var clock = Stopwatch.StartNew();
            _host.LogSim($"Phase {phaseData.Name} loaded: weather {weather}, BGM {bgm}, position {spawn?.ToString(null, System.Globalization.CultureInfo.InvariantCulture) ?? "null"}");

            void CheckCurrent(CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                EnsureWorld(worldVersion);
            }

            void SetSpawn(CancellationToken token)
            {
                CheckCurrent(token);

                if (!spawn.HasValue)
                    return;

                PlacePlayer(spawn.Value, () => CheckCurrent(token));
            }

            var needsDirector = useDefaults && ContentDirectorId != 0;

            foreach (var flag in mapEffectFlags)
                needsDirector |= flag.HasValue;

            string lastState = null;

            bool Ready(CancellationToken token)
            {
                CheckCurrent(token);
                var ready = IsMapReady(territoryId, out var state);

                if (ready && (needsDirector || useDefaults))
                {
                    var framework = EventFramework.Instance;
                    var director = framework.IsNull() ? default : framework.ContentDirector;
                    var directorReady = !director.IsNull();
                    ready = !needsDirector || directorReady;
                    state += $"; arena effect controller created={directorReady}";
                    if (ready && useDefaults)
                    {
                        ready = EnvironmentService.TryReadDefaultMapEffects(director, defaults.RequiredMapEffectCount, out var flags);
                        mapEffectFlags = flags;
                        state += $"; arena effect slots ready={ready}";
                    }
                }

                if (state != lastState)
                {
                    lastState = state;
                    _host.LogVerbose(FormattableString.Invariant($"[Arena setup] Zone {territoryId}, {clock.Elapsed.TotalSeconds:F3} s: {state}"));
                }

                return ready;
            }

            void Apply(CancellationToken token)
            {
                CheckCurrent(token);
                if (greenScreen != null)
                {
                    greenScreen.ActivateFloor();
                    SetSpawn(token);
                    _host.LogRuntime("Zone 1 has loaded the green screen floor and you are on it.");
                }
                else if (!placeBeforeReady)
                {
                    SetSpawn(token);
                }

                _host.EnvironmentService.SetWeather(weather);
                CheckCurrent(token);
                _host.EnvironmentService.SetBgm(bgm);
            }

            return _phaseApplication.ApplyAsync(token =>
            {
                if (placeBeforeReady)
                    SetSpawn(token);
            }, Apply, Ready, async token =>
            {
                if (applyMapEffects)
                {
                    // 地图就绪后，副本的部分场地组仍可能在加载。
                    await _phaseApplication.ApplyMapEffectsAsync(mapEffectFlags, (slot, mask) =>
                    {
                        CheckCurrent(token);
                        return _host.EnvironmentService.PlayMapEffectDirect(slot, mask, logFailure: false);
                    }, token);
                }

                CheckCurrent(token);
                _host.LogVerbose(FormattableString.Invariant($"[Arena setup] Zone {territoryId}, {clock.Elapsed.TotalSeconds:F3} s: phase \"{phaseData.Name}\" is ready."));
            });
        }
    }
}
