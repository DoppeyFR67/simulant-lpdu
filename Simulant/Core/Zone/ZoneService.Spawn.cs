using Simulant.Game;
using Simulant.Game.Data;
using Simulant.Game.FFCS.Client.Game;
using Simulant.Game.FFCS.Client.Graphics.Environment;
using Simulant.Game.FFCS.Client.LayoutEngine;
using System;
using System.Diagnostics;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using TerritoryType = Lumina.Excel.Sheets.TerritoryType;

namespace Simulant.Core.Zone
{
    internal sealed partial class ZoneService
    {
        internal uint CurrentTerritoryId
        {
            get
            {
                var tracked = _host.CurrentTerritoryId;
                if (tracked != 0)
                    return tracked;

                var connection = GameInterop.Connection;
                var game = GameMain.Instance;
                if (connection == null || game.IsNull())
                    return 0;

                try
                {
                    return game.CurrentTerritoryTypeId.Get();
                }
                catch (Exception) when (!ReferenceEquals(connection, GameInterop.Connection))
                {
                    return 0;
                }
            }
        }

        internal Task<SpawnPoint[]> GetSpawnPointsAsync(uint territoryId)
        {
            lock (_stateGate)
            {
                if (territoryId == _simulatedTerritoryId && _spawnData != null)
                    return Task.FromResult(_spawnData.Points);
            }

            var data = GameDataService.Instance;
            return Task.Run(() => data.GetSheet<TerritoryType>().TryGetRow(territoryId, out var territory)
                ? TerritorySpawnData.Scan(data, territory).Points : Array.Empty<SpawnPoint>());
        }

        internal bool TryMoveToSpawnPoint(uint territoryId, int worldGeneration, SpawnPoint point)
        {
            void CheckCurrent()
            {
                if (!_host.FirewallEnabled || _host.WorldGeneration != worldGeneration || !IsMapReady(territoryId, out _))
                    throw new OperationCanceledException("Wait for the map to finish loading before you go to a spawn point.");
            }

            try
            {
                CheckCurrent();
                var connection = GameInterop.Connection ?? throw new InvalidOperationException("The game has disconnected.");
                connection.RunInFrame(() => PlacePlayer(point.Position, CheckCurrent));
                _host.LogSim($"Moved to spawn point: {point}");
                return true;
            }
            catch (Exception error)
            {
                _host.LogWarning("Could not go to the spawn point: " + error.Message);
                return false;
            }
        }

        internal async Task SwitchSceneVariantAsync(uint territoryId, uint layerFilterKey)
        {
            var connection = GameInterop.Connection ?? throw new InvalidOperationException("The game has disconnected.");
            var worldGeneration = _host.WorldGeneration;
            var data = GameDataService.Instance;
            var territory = data.GetSheet<TerritoryType>().GetRow(territoryId);
            var spawns = TerritorySpawnData.Scan(data, territory, layerFilterKey);
            byte weather = 0;

            void CheckCurrent()
            {
                if (!_host.FirewallEnabled || !IsInSimulatedTerritory ||
                    _host.WorldGeneration != worldGeneration || !ReferenceEquals(connection, GameInterop.Connection))
                    throw new OperationCanceledException("The sim zone of this scene change no longer exists.");
            }

            connection.RunInFrame(() =>
            {
                CheckCurrent();
                if (!IsMapReady(territoryId, out _))
                    throw new InvalidOperationException("Wait for the zone to finish loading before you change the layout.");

                weather = EnvManager.Instance.ActiveWeather;
                PlacePlayer(spawns.Recommended?.Position, CheckCurrent, layerFilterKey);
                lock (_stateGate)
                    _spawnData = spawns;
            });

            bool Ready()
            {
                CheckCurrent();
                return IsMapReady(territoryId, out _) && GameMain.Instance.CurrentTerritoryFilterKey == layerFilterKey;
            }

            await _phaseApplication.WaitUntilAsync(_ => Ready(), CancellationToken.None, "the new layout");
            if (weather == 0)
                weather = TerritoryEnvironmentData.ReadDefaults(data, territoryId).Weather;

            if (weather != 0)
                connection.RunInFrame(() =>
                {
                    if (!Ready())
                        throw new OperationCanceledException("The layout changed while the weather was being restored.");

                    _host.EnvironmentService.SetWeather(weather);
                });
        }

        private void PlacePlayer(Vector3? position, Action checkCurrent, uint? layerFilterKey = null)
        {
            checkCurrent();
            var me = _host.EntityProvider.GetMyself() ?? throw new InvalidOperationException("Could not find your character, so the spawn point cannot be set.");
            checkCurrent();
            // 用 ActorSetPos 同步位置，避免角色停在半空。
            me.ActorSetPos(position ?? me.Pos3D, me.Heading, layerFilterKey);
        }

        private Task PrepareSpawns(TerritoryType? territory, int worldVersion)
        {
            if (!territory.HasValue)
                return Task.CompletedTask;

            try
            {
                var spawns = TerritorySpawnData.Scan(GameDataService.Instance, territory.Value);
                lock (_stateGate)
                {
                    EnsureWorld(worldVersion);
                    _spawnData = spawns;
                }

                return OpenEntranceAsync(territory.Value.RowId, spawns.BarrierLayoutIds, worldVersion);
            }
            catch (Exception error)
            {
                if (!(error is OperationCanceledException))
                    _host.LogWarning("Could not read spawn points: " + error.Message);
                return Task.CompletedTask;
            }
        }

        private async Task OpenEntranceAsync(uint territoryId, uint[] layoutIds, int worldVersion)
        {
            if (layoutIds.Length == 0)
                return;

            var clock = Stopwatch.StartNew();
            try
            {
                await _entranceApplication.ApplyAsync(async token =>
                {
                    await _entranceApplication.WaitUntilAsync(current =>
                    {
                        EnsureWorld(worldVersion);
                        return IsMapReady(territoryId, out _);
                    }, token, "the map layout around the entrance circle");

                    var connection = GameInterop.Connection ?? throw new OperationCanceledException("The game has disconnected.");
                    var cleared = 0;
                    connection.RunInFrame(() =>
                    {
                        token.ThrowIfCancellationRequested();
                        EnsureWorld(worldVersion);
                        if (!IsMapReady(territoryId, out _))
                            throw new OperationCanceledException("The map layout of the entrance circle has changed.");

                        var world = LayoutWorld.Instance();
                        var layout = world.ActiveLayout;
                        foreach (var id in layoutIds)
                        {
                            token.ThrowIfCancellationRequested();
                            var group = world.GetLayoutInstance(InstanceType.SharedGroup, id);
                            if (group.IsNull() || group.Layout.Ptr != layout.Ptr)
                                continue;

                            group.SetActive(false);
                            group.SetColliderActive(false);
                            cleared++;
                        }
                    });

                    _host.LogVerbose(FormattableString.Invariant(
                        $"[Entrance circle] Zone {territoryId}, {clock.Elapsed.TotalSeconds:F3} s: {cleared} of {layoutIds.Length} arena groups removed."));
                });
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception error)
            {
                _host.LogWarning("Could not remove the entrance circle: " + error.Message);
            }
        }
    }
}
