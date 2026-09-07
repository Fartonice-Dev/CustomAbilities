using System.Collections.Generic;
using CustomAbilities.Services;
using HarmonyLib;
using ProjectM;
using Unity.Collections;
using Unity.Entities;
using Stunlock.Core;
using CustomAbilities.Resources;
using CustomAbilities.Models;

namespace CustomAbilities.Patches;

[HarmonyPatch]
internal static class ReplaceAbilityOnSlotSystemPatch
{
    static EntityManager EntityManager => Core.EntityManager;

    // Edge-driven stale-weapon cleanup. OnUpdatePrefix runs every frame and previously called
    // RemoveStaleWeaponEquipBuffs (a world Buff scan) once per unarmed player per frame. That
    // scaled as O(players x world buffs) and produced the 100-242 ms spikes. Now a player is swept
    // exactly once when they first become unarmed. The sweep is strictly edge-driven; there is no
    // periodic resweep, so the weapon-buff scan cannot recur for idle unarmed players.
    private static readonly HashSet<Entity> _trackedUnarmedCharacters = new();
    private static readonly Queue<Entity> _pendingWeaponCleanup = new();

    [HarmonyPatch(typeof(ReplaceAbilityOnSlotSystem), nameof(ReplaceAbilityOnSlotSystem.OnUpdate))]
    [HarmonyPrefix]
    static void OnUpdatePrefix(ReplaceAbilityOnSlotSystem __instance)
    {
        if (!Core._initialized) return;

        NativeArray<Entity> entities = __instance.__query_1482480545_0.ToEntityArray(Allocator.Temp);

        try
        {
            foreach (Entity buffEntity in entities)
            {
                try
                {
                    if (!EntityManager.Exists(buffEntity)) continue; // destroyed by the unarmed cleanup earlier in this loop

                    PrefabGUID prefabGUID = EntityManager.GetComponentData<PrefabGUID>(buffEntity);
                    if (prefabGUID.IsEmpty()) continue;

                    if (prefabGUID.Equals(PrefabGUIDs.AB_Feed_01_EnemyTarget_Debuff))
                        continue; // Skip this specific buff

                    string prefabName = PrefabGUIDsExtensions.GetPrefabGUIDName(prefabGUID);
                    if (string.IsNullOrEmpty(prefabName)) continue; // Skip if prefabName is invalid
                    // Core.Log.LogInfo($"[ReplaceAbilityOnSlotSystemPatch Prefix] - Processing Buff Entity: {buffEntity} with Prefab: {prefabName}");

                    // Unarmed keeps the last weapon in the Equipment.WeaponSlot, so item abilities
                    // must not be merged onto the unarmed equip buff or the last weapon's forged
                    // abilities leak through while unarmed.
                    bool isUnarmed = prefabName.Contains("unarmed", Il2CppSystem.StringComparison.OrdinalIgnoreCase);

                    if (!buffEntity.TryGetComponent(out EntityOwner entityOwner) || entityOwner.Owner == Entity.Null || !EntityManager.Exists(entityOwner.Owner)) continue;
                    else if (EntityManager.HasComponent<PlayerCharacter>(entityOwner.Owner))
                    {
                        Entity character = entityOwner.Owner;

                        // Clear the unarmed marker whenever the player holds any other equip buff, so
                        // a subsequent unarm transition is detected and swept exactly once.
                        if (!isUnarmed)
                        {
                            _trackedUnarmedCharacters.Remove(character);
                        }

                        PlayerData playerData = PlayerDataService.GetPlayerData(character);
                        int[] abilitySlotPrefabGUIDs = null;

                        int[] formOverride = AbilityAPI.RunFormAbilityOverrides(character, prefabGUID);
                        if (formOverride != null)
                        {
                            AbilityService.ApplyAbilities(character, buffEntity, formOverride, 9);
                            continue;
                        }

                        if (isUnarmed ||
                            prefabName.Contains("weapon", Il2CppSystem.StringComparison.OrdinalIgnoreCase))
                        {
                            // When the player becomes unarmed, remove any stale weapon equip buffs
                            // left behind by a forge refresh so their forged abilities do not stick.
                            // Queue the sweep once per transition instead of scanning every frame.
                            if (isUnarmed && _trackedUnarmedCharacters.Add(character))
                            {
                                _pendingWeaponCleanup.Enqueue(character);
                            }

                            // item abilities take priority over categorical abilities
                            // get the player's equipment component
                            Equipment equipment = EntityManager.GetComponentData<Equipment>(character);
                            EquipmentSlot weaponSlot = equipment.WeaponSlot;
                            Entity itemEntity = weaponSlot.SlotEntity._Entity;

                            // first we get the categorical abilities
                            foreach (var category in AbilityService.weaponCategories)
                            {
                                if (prefabName.Contains(category, Il2CppSystem.StringComparison.OrdinalIgnoreCase) && abilitySlotPrefabGUIDs == null)
                                {
                                    AbilityService.WeaponCategoryToDefaultEquipBuff.TryGetValue(category, out var defaultEquipBuff);
                                    playerData.AbilitySlotDefinitions.TryGetValue(defaultEquipBuff._Value, out abilitySlotPrefabGUIDs);
                                    break;
                                }
                            }

                            // then we check if there are item abilities.
                            // item abilities belong to the equipped weapon, so skip them while unarmed
                            if (!isUnarmed && EntityManager.Exists(itemEntity) && ItemDataService.HasItemData(itemEntity))
                            {
                                Services.ItemData itemData = ItemDataService.GetItemData(itemEntity);
                                int[] itemAbilitySlotPrefabGUIDs = itemData.AbilityGUIDs;

                                // now we want to merge them.
                                // item ones take priority, so we overwrite the categorical ones if the
                                // item ones are not 0
                                if (abilitySlotPrefabGUIDs == null)
                                {
                                    abilitySlotPrefabGUIDs = itemAbilitySlotPrefabGUIDs;
                                }
                                else if (itemAbilitySlotPrefabGUIDs != null)
                                {
                                    // Clone only when we actually merge, so persisted category data is
                                    // never mutated and no array is allocated in the common case.
                                    abilitySlotPrefabGUIDs = (int[])abilitySlotPrefabGUIDs.Clone();
                                    for (int i = 0; i < abilitySlotPrefabGUIDs.Length; i++)
                                    {
                                        if (itemAbilitySlotPrefabGUIDs.Length > i && itemAbilitySlotPrefabGUIDs[i] != 0)
                                        {
                                            abilitySlotPrefabGUIDs[i] = itemAbilitySlotPrefabGUIDs[i];
                                        }
                                    }
                                }
                            }

                            // Always keep the array non-null so ApplyAbilities performs its buffer
                            // fix-up. Clone before HandleSpecialCases only when handlers exist, since
                            // they (and only they) can mutate the array in place.
                            if (abilitySlotPrefabGUIDs == null)
                            {
                                abilitySlotPrefabGUIDs = new int[8]; // default size for ability slots
                            }
                            else if (AbilityAPI.HasSpecialCaseHandlers)
                            {
                                abilitySlotPrefabGUIDs = (int[])abilitySlotPrefabGUIDs.Clone();
                            }

                            abilitySlotPrefabGUIDs = AbilityService.HandleSpecialCases(character, prefabGUID, abilitySlotPrefabGUIDs);

                            AbilityService.ApplyAbilities(character, buffEntity, abilitySlotPrefabGUIDs);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Core.Log.LogError($"ReplaceAbilityOnSlotSystemPatch Prefix: Exception processing entity {buffEntity.Index}: {ex.Message}");
                }
            }

            ProcessPendingWeaponCleanup();
        }
        finally
        {
            entities.Dispose();
        }
    }

    // Drains the one-shot queue built from unarm transitions. All characters that
    // need a sweep in this tick are collected first and matched against a single
    // weapon-equip-buff scan, so the cost is one pass instead of one full scan per
    // unarmed player. The periodic safety resweep was removed: the sweep is now
    // strictly edge-driven, so the full scan cannot recur for idle unarmed players.
    static void ProcessPendingWeaponCleanup()
    {
        List<Entity> dead = null;
        foreach (Entity character in _trackedUnarmedCharacters)
        {
            if (character == Entity.Null || !EntityManager.Exists(character))
            {
                dead ??= new List<Entity>();
                dead.Add(character);
            }
        }

        HashSet<Entity> toSweep = null;

        int queued = _pendingWeaponCleanup.Count;
        for (int i = 0; i < queued; i++)
        {
            Entity character = _pendingWeaponCleanup.Dequeue();
            if (character == Entity.Null || !EntityManager.Exists(character) || !EntityManager.HasComponent<PlayerCharacter>(character)) continue;
            (toSweep ??= new HashSet<Entity>()).Add(character);
        }

        if (toSweep != null)
        {
            RemoveStaleWeaponEquipBuffs(toSweep);
        }

        if (dead != null)
        {
            foreach (Entity character in dead)
            {
                _trackedUnarmedCharacters.Remove(character);
            }
        }
    }

    // Removes any weapon equip buff left on players who are now unarmed. Weapon equip buffs are
    // identified by their prefab name prefix "EquipBuff_Weapon" (this covers every weapon variant,
    // including the Ability01/02/03 and unique/legendary buffs). The unarmed equip buff is excluded.
    // Werewolf form buffs (Buff_General_Shapeshift_Werewolf_*) do not match the prefix and are kept.
    // The whole batch shares a single weapon-equip-buff scan instead of scanning the world per player.
    static void RemoveStaleWeaponEquipBuffs(HashSet<Entity> characters)
    {
        if (characters == null || characters.Count == 0) return;

        NativeArray<Entity> buffEntities = EntityService.GetWeaponEquipBuffEntitiesWithOwner();
        List<Entity> toRemove = null;

        try
        {
            foreach (Entity buffEntity in buffEntities)
            {
                if (buffEntity == Entity.Null || !EntityManager.Exists(buffEntity)) continue;
                if (!buffEntity.TryGetComponent(out EntityOwner entityOwner)) continue;
                if (entityOwner.Owner == Entity.Null || !characters.Contains(entityOwner.Owner)) continue;

                PrefabGUID prefabGUID = EntityManager.GetComponentData<PrefabGUID>(buffEntity);
                if (prefabGUID.Equals(PrefabGUIDs.EquipBuff_Weapon_Unarmed_Start01)) continue;

                string prefabName = PrefabGUIDsExtensions.GetPrefabGUIDName(prefabGUID);
                if (string.IsNullOrEmpty(prefabName)) continue;
                if (!prefabName.StartsWith("EquipBuff_Weapon", System.StringComparison.OrdinalIgnoreCase)) continue;

                toRemove ??= new List<Entity>();
                toRemove.Add(buffEntity);
            }
        }
        finally
        {
            buffEntities.Dispose();
        }

        if (toRemove == null) return;

        foreach (Entity buffEntity in toRemove)
        {
            if (EntityManager.Exists(buffEntity))
            {
                BuffService.DestroyBuff(buffEntity);
            }
        }
    }
}