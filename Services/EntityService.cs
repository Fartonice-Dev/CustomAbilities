using Unity.Entities;
using ProjectM;
using ProjectM.Network;
using Stunlock.Core;
using Unity.Collections;
using Il2CppInterop.Runtime;

namespace CustomAbilities.Services;

public static class EntityService
{
  static EntityManager EntityManager => Core.EntityManager;

  // Cached query for buff entities that also carry an owner. Reusable across callers and never
  // reallocated per call. The previous GetEntitiesByComponentTypes created a native EntityQuery on
  // every invocation and never disposed it, which was a strong contributor to the lag spikes.
  private static EntityQuery _buffPrefabOwnerQuery;

  /// <summary>
  /// Returns all buff entities that have a PrefabGUID and an EntityOwner. The query is cached and
  /// reused, so repeated calls do not allocate or leak a native query. Caller owns and disposes the
  /// returned NativeArray.
  /// </summary>
  public static NativeArray<Entity> GetBuffEntitiesWithOwner()
  {
    if (_buffPrefabOwnerQuery == default)
    {
      var builder = new EntityQueryBuilder(Allocator.Temp)
        .AddAll(new(Il2CppType.Of<Buff>(), ComponentType.AccessMode.ReadWrite))
        .AddAll(new(Il2CppType.Of<PrefabGUID>(), ComponentType.AccessMode.ReadWrite))
        .AddAll(new(Il2CppType.Of<EntityOwner>(), ComponentType.AccessMode.ReadWrite));

      _buffPrefabOwnerQuery = Core.EntityManager.CreateEntityQuery(ref builder);
    }

    return _buffPrefabOwnerQuery.ToEntityArray(Allocator.Temp);
  }

  // Weapon equip buffs carry a WeaponLevel component (the game's own
  // WeaponLevelSystem_Spawn archetype). Requiring it here narrows the query to
  // weapon equip buffs only, so stale-weapon cleanup no longer scans every buff
  // entity in the world. Caller owns and disposes the returned NativeArray.
  private static EntityQuery _weaponEquipBuffOwnerQuery;

  public static NativeArray<Entity> GetWeaponEquipBuffEntitiesWithOwner()
  {
    if (_weaponEquipBuffOwnerQuery == default)
    {
      var builder = new EntityQueryBuilder(Allocator.Temp)
        .AddAll(new(Il2CppType.Of<Buff>(), ComponentType.AccessMode.ReadWrite))
        .AddAll(new(Il2CppType.Of<PrefabGUID>(), ComponentType.AccessMode.ReadWrite))
        .AddAll(new(Il2CppType.Of<EntityOwner>(), ComponentType.AccessMode.ReadWrite))
        .AddAll(new(Il2CppType.Of<WeaponLevel>(), ComponentType.AccessMode.ReadWrite));

      _weaponEquipBuffOwnerQuery = Core.EntityManager.CreateEntityQuery(ref builder);
    }

    return _weaponEquipBuffOwnerQuery.ToEntityArray(Allocator.Temp);
  }

  public static bool TryFindPlayer(string playerName, out Entity playerEntity, out Entity userEntity)
  {
    // if the playerName is null or empty, we return false
    if (string.IsNullOrEmpty(playerName))
    {
      playerEntity = Entity.Null;
      userEntity = Entity.Null;
      return false;
    }

    playerEntity = Entity.Null;
    userEntity = Entity.Null;

    var userEntities = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<User>())
                       .ToEntityArray(Allocator.Temp);

    foreach (var entity in userEntities)
    {
      var userData = EntityManager.GetComponentData<User>(entity);
      if (userData.CharacterName.ToString().Equals(playerName, StringComparison.OrdinalIgnoreCase))
      {
        userEntity = entity;
        playerEntity = userData.LocalCharacter._Entity;
        return true;
      }
    }

    return false;
  }

  public static NativeArray<Entity> GetEntitiesByComponentTypes<T1, T2>(bool includeAll = false, bool includeDisabled = false, bool includeSpawn = false, bool includePrefab = false, bool includeDestroyed = false)
  {
    EntityQueryOptions options = EntityQueryOptions.Default;
    if (includeAll) options |= EntityQueryOptions.IncludeAll;
    if (includeDisabled) options |= EntityQueryOptions.IncludeDisabled;
    if (includeSpawn) options |= EntityQueryOptions.IncludeSpawnTag;
    if (includePrefab) options |= EntityQueryOptions.IncludePrefab;
    if (includeDestroyed) options |= EntityQueryOptions.IncludeDestroyTag;

    var entityQueryBuilder = new EntityQueryBuilder(Allocator.Temp)
      .AddAll(new(Il2CppType.Of<T1>(), ComponentType.AccessMode.ReadWrite))
      .AddAll(new(Il2CppType.Of<T2>(), ComponentType.AccessMode.ReadWrite))
      .WithOptions(options);

    var query = Core.EntityManager.CreateEntityQuery(ref entityQueryBuilder);

    var entities = query.ToEntityArray(Allocator.Temp);
    return entities;
  }
}
