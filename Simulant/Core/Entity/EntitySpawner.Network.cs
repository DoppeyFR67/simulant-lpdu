using Simulant.Game;
using Simulant.Game.FFCS.Client.Game.Character;
using Simulant.Game.FFCS.Client.Game.Network;
using Simulant.Game.FFCS.Client.Game.Object;
using Simulant.Game.FFCS.Client.Network;
using System;
using System.Collections.Generic;

namespace Simulant.Core.Entity
{
    /// <summary>一次网络角色生成的预留记录。原生角色可能在发包后的若干帧才出现。</summary>
    internal sealed class NetworkCharacterSpawnRequest
    {
        internal NetworkCharacterSpawnRequest(EntitySpawner owner, long generation, byte index, uint entityId,
            ObjectKind objectKind, bool targetable)
        {
            Owner = owner;
            Generation = generation;
            Index = index;
            EntityId = entityId;
            ObjectKind = objectKind;
            Targetable = targetable;
        }

        public uint EntityId { get; }
        public byte Index { get; }
        internal EntitySpawner Owner { get; }
        internal long Generation { get; }
        internal ObjectKind ObjectKind { get; }
        internal bool Targetable { get; }
        internal Action SendPacket { get; set; }
        internal Character Entity { get; set; }
        internal bool CancellationRequested { get; set; }
        internal bool Released { get; set; }
    }

    public sealed partial class EntitySpawner
    {
        private const int NetworkCharacterCapacity = 100;
        private readonly Dictionary<byte, NetworkCharacterSpawnRequest> _networkSpawns =
            new Dictionary<byte, NetworkCharacterSpawnRequest>();
        private long _networkWorldGeneration = 1;

        internal void BeginSpawnNetworkBNpc(NetworkNpcSpawnSpec spec, out NetworkCharacterSpawnRequest request, uint? petOwnerId = null)
        {
            request = null;

            if (spec == null)
                throw new ArgumentNullException(nameof(spec));

            // 国服/国际服 7.58。
            // HandleSpawnNpcPacket 在入生成队列前按 CommonSpawnData.SubKind 判断宠物，
            // 宠物分支还会读取同一结构的 OwnerId。
            BeginSpawnNetworkCharacter(ObjectKind.BattleNpc, spec.Targetable,
                index => spec.ToPacket(index, petOwnerId), PacketDispatcher.HandleSpawnNpcPacket, out request);
        }

        internal void BeginSpawnNetworkPlayer(NetworkPlayerSpawnSpec spec, out NetworkCharacterSpawnRequest request,
            bool deferDispatch = false)
        {
            request = null;

            if (spec == null)
                throw new ArgumentNullException(nameof(spec));

            BeginSpawnNetworkCharacter(ObjectKind.Pc, spec.Targetable, index =>
            {
                var source = spec.AppearanceSource ?? _provider.GetMyself()
                    ?? throw new InvalidOperationException("Could not find a player character to copy the look from.");
                return spec.ToPacket(index, PlayerAppearanceSnapshot.Capture(source));
            }, PacketDispatcher.HandleSpawnPlayerPacket, out request, deferDispatch);
        }

        private void BeginSpawnNetworkCharacter<TPacket>(ObjectKind objectKind,
            bool targetable, Func<byte, TPacket> buildPacket, Action<uint, TPacket> dispatchPacket,
            out NetworkCharacterSpawnRequest reservedRequest, bool deferDispatch = false)
        {
            reservedRequest = null;

            lock (_gate)
            {
                ValidateNetworkSpawn(objectKind);

                var manager = CharacterManager.Instance();
                var objects = GameObjectManager.Instance().Objects.IndexSorted;
                var index = FindFreeNetworkIndex(manager, objects);
                var entityId = NextAvailableId(manager, objects, objectKind == ObjectKind.Pc);
                var packet = buildPacket(index);

                var request = new NetworkCharacterSpawnRequest(this, _networkWorldGeneration, index, entityId,
                    objectKind, targetable)
                {
                    SendPacket = () => dispatchPacket(entityId, packet)
                };
                // 必须在发包前预留；生成包按槽排队，不能在等待期间用另一种路径占用同槽。
                _networkSpawns.Add(index, request);
                // 即使发包及回滚都失败，调用会话也必须能拿到请求并继续承担回收责任。
                reservedRequest = request;

                if (!deferDispatch)
                    DispatchNetworkCharacter(request);
            }
        }

        /// <summary>发送已预留的生成包。调用方可先取得整队 ID，再逐个发包。</summary>
        internal void DispatchNetworkCharacter(NetworkCharacterSpawnRequest request)
        {
            lock (_gate)
            {
                ValidateNetworkRequestOwner(request);
                if (!IsCurrentNetworkRequest(request) || request.CancellationRequested || request.SendPacket == null)
                    throw new InvalidOperationException("This network spawn request was already sent, cancelled or belongs to another zone.");

                try
                {
                    ValidateNetworkSpawn(request.ObjectKind);
                    // 预留期间客户端仍在运行，发送之前重新检查原生槽位。
                    var manager = CharacterManager.Instance();
                    var objects = GameObjectManager.Instance().Objects.IndexSorted;
                    var index = request.Index;
                    if (manager.GetBattleCharaPtr(index) != IntPtr.Zero ||
                        !objects[index * 2].IsNull() || !objects[index * 2 + 1].IsNull())
                        throw new InvalidOperationException("The reserved network slot is already in use, so nothing was spawned.");

                    var send = request.SendPacket;
                    // 发包即使抛错也可能已入原生队列，此后按已发包回收。
                    request.SendPacket = null;
                    send();
                }
                catch (Exception spawnError)
                {
                    try
                    {
                        CancelNetworkCore(request);
                    }
                    catch (Exception cleanupError)
                    {
                        LogCleanupError("Could not cancel a failed network spawn: ", cleanupError);
                        throw new AggregateException("A network spawn failed and could not be cancelled. It will be cleaned up on the next try.", spawnError, cleanupError);
                    }

                    throw;
                }
            }
        }

        private void ValidateNetworkSpawn(ObjectKind objectKind)
        {
            EnsureWorldReady();

            if (_networkSpawnAllowed == null || !_networkSpawnAllowed())
                throw new InvalidOperationException("Network entities cannot be spawned now. Finish the setup first. Without developer mode the firewall must be on too.");

            EnsureNetworkDespawnFunction();
            var spawnFunction = objectKind == ObjectKind.Pc
                ? PacketDispatcher.HandleSpawnPlayerPacketFuncPtr
                : PacketDispatcher.HandleSpawnNpcPacketFuncPtr;

            if (spawnFunction == IntPtr.Zero)
                throw new InvalidOperationException("The network spawn function was not found.");

            if (PacketDispatcher.HandleActorControlFuncPtr == IntPtr.Zero)
                throw new InvalidOperationException("The character control function was not found, so the network character cannot be made targetable.");
        }

        /// <summary>将已在场的网络角色登记到现有的回收流程。</summary>
        // 注：这会将已有的召唤兽当做模拟召唤兽，如果召唤兽被收回或替换，退出模拟时不会恢复。
        internal void OwnNetworkCharacter(Character entity)
        {
            lock (_gate)
            {
                EnsureWorldReady();
                EnsureNetworkDespawnFunction();
                var slot = entity.Identity.Slot;
                if (slot == 0 || slot >= NetworkCharacterCapacity * 2 || (slot & 1) != 0 ||
                    CharacterManager.Instance().GetBattleCharaPtr(slot / 2) != entity.Address ||
                    GameObjectManager.Instance().Objects.IndexSorted[slot].Ptr != entity.Address)
                    throw new InvalidOperationException("The slots of this character do not match in the battle table and the object table.");

                var index = (byte)(slot / 2);
                var request = new NetworkCharacterSpawnRequest(this, _networkWorldGeneration, index, entity.Id,
                    entity.ObjectKind, targetable: false);
                _networkSpawns.Add(index, request);
                RegisterNetworkCharacter(request, entity);
            }
        }

        internal Character TryCompleteNetworkCharacter(NetworkCharacterSpawnRequest request)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            lock (_gate)
            {
                EnsureWorldReady();
                ValidateNetworkRequestOwner(request);

                if (!IsCurrentNetworkRequest(request) || request.CancellationRequested)
                    throw new InvalidOperationException("This network spawn request was cancelled or belongs to another zone.");

                if (request.SendPacket != null)
                    return null;

                EnsureNetworkTables();
                var manager = CharacterManager.Instance();
                var objects = GameObjectManager.Instance().Objects.IndexSorted;
                var pointer = manager.GetBattleCharaPtr(request.Index);
                var objectSlot = (ushort)(request.Index * 2);
                var indexed = objects[objectSlot];
                ValidateNetworkOccupant(request, pointer);
                ValidateNetworkOccupant(request, indexed.Ptr);

                if (pointer == IntPtr.Zero || indexed.IsNull())
                {
                    if (pointer == IntPtr.Zero && indexed.IsNull() && !objects[objectSlot + 1].IsNull())
                        throw new InvalidOperationException($"The extra slot of network slot {request.Index} is used by another object.");

                    return null;
                }

                if (pointer != indexed.Ptr)
                    throw new InvalidOperationException($"The two object table pointers of network slot {request.Index} do not match.");

                if (request.Entity != null)
                {
                    if (!_registry.MatchesCurrent(request.Entity))
                        throw new InvalidOperationException("This network character no longer exists, so its old spawn request cannot be registered again.");

                    return request.Entity;
                }

                var entity = _registry.RegisterCreated(objectSlot) as Character;

                if (entity == null || entity.Address != pointer || entity.Id != request.EntityId)
                    throw new InvalidOperationException("Could not register the network character: the object table does not match the spawn request.");

                RegisterNetworkCharacter(request, entity);

                // 先登记回收责任，再初始化；控制调用失败时，取消请求仍能回收本次实体。
                try
                {
                    // AnoMech 1646a706 的 SimPartyNpc.OnPacketSpawned 用 0xC8 完成玩家入场。
                    if (request.ObjectKind == ObjectKind.Pc)
                        entity.ActorControl(ActorControlCategory.ZoneIn);

                    entity.SetTargetable(request.Targetable);
                }
                catch
                {
                    request.CancellationRequested = true;
                    throw;
                }

                return entity;
            }
        }

        private void RegisterNetworkCharacter(NetworkCharacterSpawnRequest request, Character entity)
        {
            request.Entity = entity;
            _owned.Add(entity.Identity, new OwnedEntity
            {
                Entity = entity,
                NetworkRequest = request
            });
        }

        internal void CancelNetworkCharacter(NetworkCharacterSpawnRequest request)
        {
            if (request == null)
                return;

            lock (_gate)
            {
                ValidateNetworkRequestOwner(request);
                CancelNetworkCore(request);
            }
        }

        private void CancelNetworkCore(NetworkCharacterSpawnRequest request)
        {
            // 换图后的请求只作废，绝不读取或销毁新世界同槽的对象。
            if (!IsCurrentNetworkRequest(request))
                return;

            if (request.Index == 0 || request.Index >= NetworkCharacterCapacity)
                throw new ArgumentOutOfRangeException(nameof(request), "Invalid network slot for a sim character.");

            request.CancellationRequested = true;
            if (request.SendPacket != null)
            {
                // 只预留过托管槽位，无需向客户端发送回收包。
                request.SendPacket = null;
                ReleaseNetworkReservation(request);
                return;
            }

            EnsureNetworkDespawnFunction();
            var manager = CharacterManager.Instance();
            var objects = GameObjectManager.Instance().Objects.IndexSorted;
            var objectSlot = request.Index * 2;
            var pointer = manager.GetBattleCharaPtr(request.Index);
            var indexed = objects[objectSlot];
            ValidateNetworkOccupant(request, pointer);
            ValidateNetworkOccupant(request, indexed.Ptr);

            if (pointer != IntPtr.Zero && indexed.Ptr != IntPtr.Zero && pointer != indexed.Ptr)
                throw new InvalidOperationException($"Cannot remove the network character: the two object table pointers of slot {request.Index} do not match.");

            if (pointer == IntPtr.Zero && indexed.IsNull() && !objects[objectSlot + 1].IsNull())
                throw new InvalidOperationException($"Cannot remove the network character: slot {request.Index} only holds an extra object of unknown origin.");

            if ((pointer != IntPtr.Zero || !indexed.IsNull()) && request.Entity != null &&
                !_registry.MatchesCurrent(request.Entity))
                throw new InvalidOperationException($"Cannot remove the network character: slot {request.Index} has been reused. It stays on the cleanup list.");

            // 空槽也要发取消包，否则尚未消费的生成包仍会在后续帧创建角色。
            if (request.Entity != null)
                _registry.Invalidate(request.Entity);

            PacketDispatcher.HandleDespawnCharacterPacket(new DespawnCharacterPacket { Index = request.Index });

            if (manager.GetBattleCharaPtr(request.Index) != IntPtr.Zero ||
                !objects[objectSlot].IsNull() || !objects[objectSlot + 1].IsNull())
                throw new InvalidOperationException($"Network slot {request.Index} is not empty yet. It stays on the cleanup list.");

            if (request.Entity != null)
                _owned.Remove(request.Entity.Identity);

            ReleaseNetworkReservation(request);
        }

        private void ReleaseNetworkReservation(NetworkCharacterSpawnRequest request)
        {
            _networkSpawns.Remove(request.Index);
            request.Released = true;
        }

        private byte FindFreeNetworkIndex(CharacterManager manager, GameObjectPtrs objects)
        {
            // 0 是自身玩家的网络槽，不能用于模拟角色。
            for (byte index = 1; index < NetworkCharacterCapacity; index++)
            {
                if (_networkSpawns.ContainsKey(index) || manager.GetBattleCharaPtr(index) != IntPtr.Zero)
                    continue;

                if (objects[index * 2].IsNull() && objects[index * 2 + 1].IsNull())
                    return index;
            }

            throw new InvalidOperationException("No free network slot for another sim character.");
        }

        private void ValidateNetworkOccupant(NetworkCharacterSpawnRequest request, IntPtr pointer)
        {
            if (pointer == IntPtr.Zero)
                return;

            var native = pointer.As<GameObject>();

            if (native.EntityId != request.EntityId || native.ObjectKind != request.ObjectKind ||
                native.ObjectIndex != request.Index * 2 ||
                (request.Entity != null && request.Entity.Address != pointer))
                throw new InvalidOperationException($"Network slot {request.Index} is used by another entity now, so it cannot be removed by slot. It stays on the cleanup list.");
        }

        private bool IsCurrentNetworkRequest(NetworkCharacterSpawnRequest request)
            => !request.Released && request.Generation == _networkWorldGeneration &&
                _networkSpawns.TryGetValue(request.Index, out var current) && ReferenceEquals(current, request);

        private void ValidateNetworkRequestOwner(NetworkCharacterSpawnRequest request)
        {
            if (!ReferenceEquals(request.Owner, this))
                throw new ArgumentException("This network spawn request belongs to another manager.", nameof(request));
        }

        private static void EnsureNetworkTables()
        {
            if (CharacterManager.InstancePtr == IntPtr.Zero || GameObjectManager.InstancePtr == IntPtr.Zero)
                throw new InvalidOperationException("The network object table is not ready yet.");
        }

        private static void EnsureNetworkDespawnFunction()
        {
            EnsureNetworkTables();

            if (PacketDispatcher.HandleDespawnCharacterPacketFuncPtr == IntPtr.Zero)
                throw new InvalidOperationException("The network despawn function was not found.");
        }

    }
}
