using System.Text;
using Unity.Entities;
using ProjectM;
using ProjectM.Network;
using Stunlock.Core;
using CustomAbilities.Models;
using CustomAbilities.Commands;
using CustomAbilities.Resources;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace CustomAbilities.Services;

internal static class PresetService
{
    // Ordered vanilla baseline slots: [0]=dash/travel, [1]=R (SpellSlot1), [2]=C (SpellSlot2), [3]=T (Ultimate).
    // Derived from the placement mapping so indices always match what the ability commands write to.
    private static readonly AbilityTypeEnum[] BaselineSlots =
    {
        AbilityService.PlacementIdToAbilityType[3],  // dash/travel
        AbilityService.PlacementIdToAbilityType[4],  // R
        AbilityService.PlacementIdToAbilityType[5],  // C
        AbilityService.PlacementIdToAbilityType[6]   // T
    };

    public static CommandResult SavePreset(Entity playerEntity, string name)
    {
        if (Plugin.BlockPresetsInCombat && IsInCombat(playerEntity))
        {
            Core.Log.LogInfo($"[PresetService] Blocked preset save for {playerEntity}: in combat");
            return new CommandResult(false, "You cannot save a preset while in combat.");
        }

        var playerData = PlayerDataService.GetPlayerData(playerEntity);

        var snapshot = playerData.AbilitySlotDefinitions
            .ToDictionary(kvp => kvp.Key, kvp => (int[])kvp.Value.Clone());

        var baseline = ReadBaselineAbilities(playerEntity);

        var existing = playerData.Presets
            .FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        if (existing != null)
        {
            existing.AbilitySlotDefinitions = snapshot;
            existing.BaselineAbilities = baseline;
        }
        else
        {
            playerData.Presets.Add(new AbilityPreset
            {
                Name = name,
                AbilitySlotDefinitions = snapshot,
                BaselineAbilities = baseline
            });
        }

        PlayerDataService.SaveData();
        Core.Log.LogInfo($"[PresetService] Saved preset '{name}' with baseline [{string.Join(", ", baseline)}]");
        return new CommandResult(true, $"Saved current abilities as preset '{name}'.");
    }

    public static CommandResult LoadPreset(Entity playerEntity, string name)
    {
        if (Plugin.BlockPresetsInCombat && IsInCombat(playerEntity))
        {
            Core.Log.LogInfo($"[PresetService] Blocked preset load for {playerEntity}: in combat");
            return new CommandResult(false, "You cannot load a preset while in combat.");
        }

        var playerData = PlayerDataService.GetPlayerData(playerEntity);

        var preset = playerData.Presets
            .FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        if (preset == null)
        {
            return new CommandResult(false, $"No preset found with name '{name}'.");
        }

        playerData.AbilitySlotDefinitions = preset.AbilitySlotDefinitions
            .ToDictionary(kvp => kvp.Key, kvp => (int[])kvp.Value.Clone());

        if (preset.BaselineAbilities != null)
        {
            Core.Log.LogInfo($"[PresetService] Loading preset '{name}' baseline [{string.Join(", ", preset.BaselineAbilities)}]");
            ApplyBaselineAbilities(playerEntity, preset.BaselineAbilities);
        }
        else
        {
            Core.Log.LogInfo($"[PresetService] Preset '{name}' has no baseline data, skipping baseline restore");
        }

        PlayerDataService.SaveData();

        Core.StartCoroutine(AbilityService.RefreshEquipBuff(playerEntity));

        return new CommandResult(true, $"Loaded preset '{name}'. Swap weapons to update your UI.");
    }

    public static string ListPresets(Entity playerEntity, int page = 1)
    {
        var playerData = PlayerDataService.GetPlayerData(playerEntity);

        if (playerData.Presets.Count == 0)
        {
            return "You have no saved presets.";
        }

        const int pageSize = 10;
        int totalPages = (playerData.Presets.Count + pageSize - 1) / pageSize;
        page = Math.Clamp(page, 1, totalPages);

        var pagePresets = playerData.Presets
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        string pageLabel = totalPages > 1 ? $" (Page {page}/{totalPages})" : "";
        var sb = new StringBuilder($"Saved presets:{pageLabel}\n");
        foreach (var preset in pagePresets)
        {
            int weaponCount = preset.AbilitySlotDefinitions.Count;
            int totalAbilities = preset.AbilitySlotDefinitions.Values.Sum(arr => arr.Count(v => v != 0));
            sb.AppendLine($"  <color=yellow>{preset.Name}</color> - {weaponCount} weapons, {totalAbilities} abilities");
        }

        if (totalPages > 1 && page < totalPages)
        {
            sb.Append($"Use <color=green>.abilities preset list {page + 1}</color> for more.");
        }

        return sb.ToString();
    }

    public static CommandResult DeletePreset(Entity playerEntity, string name)
    {
        var playerData = PlayerDataService.GetPlayerData(playerEntity);

        var preset = playerData.Presets
            .FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        if (preset == null)
        {
            return new CommandResult(false, $"No preset found with name '{name}'.");
        }

        playerData.Presets.Remove(preset);
        PlayerDataService.SaveData();

        return new CommandResult(true, $"Deleted preset '{name}'.");
    }

    public static List<AbilityPreset> GetPresets(Entity playerEntity)
    {
        var playerData = PlayerDataService.GetPlayerData(playerEntity);

        return playerData.Presets
            .Select(p => new AbilityPreset
            {
                Name = p.Name,
                AbilitySlotDefinitions = p.AbilitySlotDefinitions.ToDictionary(kvp => kvp.Key, kvp => (int[])kvp.Value.Clone()),
                BaselineAbilities = p.BaselineAbilities != null ? (int[])p.BaselineAbilities.Clone() : null
            })
            .ToList();
    }

    private static bool IsInCombat(Entity playerEntity)
    {
        return BuffService.HasBuff(playerEntity, PrefabGUIDs.Buff_InCombat)
            || BuffService.HasBuff(playerEntity, PrefabGUIDs.Buff_InCombat_PvPVampire);
    }

    private static int[] ReadBaselineAbilities(Entity playerEntity)
    {
        int[] baseline = new int[BaselineSlots.Length];
        for (int i = 0; i < BaselineSlots.Length; i++)
        {
            AbilityTypeEnum slot = BaselineSlots[i];
            var abilityGuid = AbilityService.GetEquippedAbilityPrefabGuid(playerEntity, slot);
            baseline[i] = abilityGuid.HasValue() ? abilityGuid.GuidHash : 0;
            Core.Log.LogInfo($"[PresetService] Save: baseline[{i}] ({slot}): {baseline[i]} ({PrefabGUIDsExtensions.GetPrefabGUIDName(abilityGuid)})");
        }
        return baseline;
    }

    private static void ApplyBaselineAbilities(Entity playerEntity, int[] baseline)
    {
        for (int i = 0; i < BaselineSlots.Length; i++)
        {
            if (i >= baseline.Length || baseline[i] == 0)
            {
                Core.Log.LogInfo($"[PresetService] Load: baseline[{i}] ({BaselineSlots[i]}): empty, skipping");
                continue;
            }

            bool primary = i == 1; // index 1 is R (primary spell slot)
            Core.Log.LogInfo($"[PresetService] Load: baseline[{i}] ({BaselineSlots[i]}): equipping {baseline[i]} ({PrefabGUIDsExtensions.GetPrefabGUIDName(new PrefabGUID(baseline[i]))}), primary={primary}");
            EquipAbility(playerEntity, new PrefabGUID(baseline[i]), primary);
        }
    }

    private static void EquipAbility(Entity playerEntity, PrefabGUID abilityGuid, bool primary)
    {
        FromCharacter fromCharacter = new()
        {
            Character = playerEntity,
            User = Core.EntityManager.HasComponent<PlayerCharacter>(playerEntity)
                ? Core.EntityManager.GetComponentData<PlayerCharacter>(playerEntity).UserEntity
                : playerEntity
        };

        var componentTypes = new Il2CppStructArray<ComponentType>(2);
        componentTypes[0] = ComponentType.ReadWrite<FromCharacter>();
        componentTypes[1] = ComponentType.ReadWrite<ActivateVBloodAbilityEvent>();

        Entity eventEntity = Core.EntityManager.CreateEntity(componentTypes);
        Core.EntityManager.SetComponentData(eventEntity, fromCharacter);
        Core.EntityManager.SetComponentData(eventEntity, new ActivateVBloodAbilityEvent
        {
            AbilityGUID = abilityGuid,
            PrimarySlot = primary
        });

        Core.Log.LogInfo($"[PresetService] EquipAbility: created event entity {eventEntity.Index} for {abilityGuid} ({PrefabGUIDsExtensions.GetPrefabGUIDName(abilityGuid)}), primary={primary}");
    }
}
