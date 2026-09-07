using System.Linq;
using Unity.Entities;
using Stunlock.Core;
using ProjectM;
using CustomAbilities.Commands;
using CustomAbilities.Models;
using CustomAbilities.Resources;
using CustomAbilities.Services;

namespace CustomAbilities;

/// <summary>
/// Public API for CustomAbilities. Reference CustomAbilities.dll and call these methods from other mods.
/// Add [BepInDependency("io.vrising.CustomAbilities")] to your Plugin class.
/// </summary>
public static class AbilityAPI
{
  // Special case handlers registered by other mods.
  // Each handler receives (playerEntity, weaponEquipBuff, abilitySlotPrefabGUIDs) and returns the modified array.
  private static readonly List<Func<Entity, PrefabGUID, int[], int[]>> _specialCaseHandlers = new();

  /// <summary>
  /// Register a callback that runs during weapon equip buff application to modify the ability slot array.
  /// Use this to inject tag- or state-specific slot overrides (e.g. Beyla blood moon, Lucius).
  /// </summary>
  public static void RegisterSpecialCaseHandler(Func<Entity, PrefabGUID, int[], int[]> handler)
  {
    _specialCaseHandlers.Add(handler);
  }

  internal static int[] RunSpecialCaseHandlers(Entity playerEntity, PrefabGUID weaponEquipBuff, int[] abilitySlotPrefabGUIDs)
  {
    foreach (var handler in _specialCaseHandlers)
    {
      abilitySlotPrefabGUIDs = handler(playerEntity, weaponEquipBuff, abilitySlotPrefabGUIDs);
    }
    return abilitySlotPrefabGUIDs;
  }

  // True when at least one special-case handler is registered. Used by the hot per-frame path to
  // skip defensive array clones when nothing can mutate the ability slot data.
  internal static bool HasSpecialCaseHandlers => _specialCaseHandlers.Count > 0;

  // Form ability override handlers registered by other mods.
  // Each handler receives (playerEntity, formBuffPrefabGUID) and returns an int[] to use, or null to skip.
  // First handler to return a non-null array wins.
  private static readonly List<Func<Entity, PrefabGUID, int[]>> _formAbilityOverrideHandlers = new();

  /// <summary>
  /// Register a callback that can supply an ability slot array for a shapeshift form buff.
  /// Return a non-null int[8] to override the form's abilities, or null to pass to the next handler.
  /// First non-null result wins. Use this to define form abilities from external mods.
  /// </summary>
  public static void RegisterFormAbilityOverride(Func<Entity, PrefabGUID, int[]> handler)
  {
    _formAbilityOverrideHandlers.Add(handler);
  }

  internal static int[] RunFormAbilityOverrides(Entity playerEntity, PrefabGUID formBuffPrefabGUID)
  {
    foreach (var handler in _formAbilityOverrideHandlers)
    {
      int[] result = handler(playerEntity, formBuffPrefabGUID);
      if (result != null) return result;
    }
    return null;
  }

  // --- Ability assignment ---

  public static void SetAbility(Entity playerEntity, AbilityTypeEnum slot, PrefabGUID ability, string weaponCategory, out string warningMessage)
    => AbilityService.SetAbility(playerEntity, slot, ability, weaponCategory, out warningMessage);

  public static void SetAbilityForAllCategories(Entity playerEntity, AbilityTypeEnum slot, PrefabGUID ability, out string warningMessage)
    => AbilityService.SetAbilityForAllCategories(playerEntity, slot, ability, out warningMessage);

  public static void ClearAbilitySlot(Entity playerEntity, AbilityTypeEnum slot, string weaponCategory)
    => AbilityService.ClearAbilitySlot(playerEntity, slot, weaponCategory);

  public static void ClearAbilitySlotForAllCategories(Entity playerEntity, AbilityTypeEnum slot)
    => AbilityService.ClearAbilitySlotForAllCategories(playerEntity, slot);

  public static void ClearAllAbilitySlots(Entity playerEntity, string weaponCategory)
    => AbilityService.ClearAllAbilitySlots(playerEntity, weaponCategory);

  public static void ClearAllAbilitySlotsForAllCategories(Entity playerEntity)
    => AbilityService.ClearAllAbilitySlotsForAllCategories(playerEntity);

  // --- Item ability assignment ---

  public static bool SetItemAbility(Entity itemEntity, AbilityTypeEnum slot, PrefabGUID ability, out string reason)
    => AbilityService.SetItemAbility(itemEntity, slot, ability, out reason);

  public static void ClearItemAbility(Entity itemEntity, AbilityTypeEnum slot)
    => AbilityService.ClearItemAbility(itemEntity, slot);

  public static void ClearAllItemAbilities(Entity itemEntity)
    => AbilityService.ClearAllItemAbilities(itemEntity);

  // --- Item ability queries ---

  public static int GetItemAbility(Entity itemEntity, AbilityTypeEnum slot)
    => AbilityService.GetItemAbility(itemEntity, slot);

  public static int[] GetAllItemAbilities(Entity itemEntity)
    => AbilityService.GetAllItemAbilities(itemEntity);

  // --- Presets ---

  public static CommandResult SavePreset(Entity playerEntity, string name)
    => PresetService.SavePreset(playerEntity, name);

  public static CommandResult LoadPreset(Entity playerEntity, string name)
    => PresetService.LoadPreset(playerEntity, name);

  public static CommandResult DeletePreset(Entity playerEntity, string name)
    => PresetService.DeletePreset(playerEntity, name);

  public static List<AbilityPreset> GetPresets(Entity playerEntity)
    => PresetService.GetPresets(playerEntity);

  // --- Buff-level application ---

  public static void ApplyAbilities(Entity playerEntity, Entity buffEntity, int[] abilitySlotPrefabGUIDs, int priority = 1)
    => AbilityService.ApplyAbilities(playerEntity, buffEntity, abilitySlotPrefabGUIDs, priority);

  public static void ApplyAbilityBuff(Entity buffEntity, AbilityTypeEnum abilityType, PrefabGUID abilityGUID, int priority = 0)
    => AbilityService.ApplyAbilityBuff(buffEntity, abilityType, abilityGUID, priority);

  // --- Refresh ---

  public static void RefreshEquipBuff(Entity playerEntity)
    => Core.StartCoroutine(AbilityService.RefreshEquipBuff(playerEntity));

  // --- Spell Pool Entry ---

  /// <summary>
  /// A spell entry with an optional user-friendly alias.
  /// </summary>
  public class SpellPoolEntry
  {
    public int PrefabGuid { get; set; }
    public string Alias { get; set; }
    public int[] AllowedSlots { get; set; }
    public int[] RestrictedSlots { get; set; }
  }

  // --- Spell Pool ---

  // Legacy spell pool providers returning raw GUID lists.
  private static readonly List<Func<Entity, List<int>>> _legacySpellPoolProviders = new();

  // New spell pool providers returning rich entries with optional aliases.
  private static readonly List<Func<Entity, List<SpellPoolEntry>>> _spellPoolEntryProviders = new();

  /// <summary>
  /// Register a spell pool provider that returns spell PrefabGUID hashes available to a player.
  /// Called on-demand when querying available spells. Providers are source-agnostic;
  /// register from any mod that wants to contribute spells to a player's pool.
  /// </summary>
  public static void RegisterSpellPoolProvider(Func<Entity, List<int>> provider)
  {
    _legacySpellPoolProviders.Add(provider);
  }

  /// <summary>
  /// Register a spell pool provider that returns rich spell entries with optional aliases.
  /// </summary>
  public static void RegisterSpellPoolProvider(Func<Entity, List<SpellPoolEntry>> provider)
  {
    _spellPoolEntryProviders.Add(provider);
  }

  /// <summary>
  /// Get all spell entries available to a player from all registered providers.
  /// Deduplicated by PrefabGuid — new-style entries override legacy ones for the same GUID.
  /// Excludes 0 entries.
  /// </summary>
  public static List<SpellPoolEntry> GetAvailableSpellEntries(Entity playerEntity)
  {
    // Collect every raw entry keyed by PrefabGuid. Legacy providers contribute a bare entry;
    // rich providers overlay legacy entries for the same GUID, preserving the original precedence.
    var grouped = new Dictionary<int, List<SpellPoolEntry>>();

    foreach (var provider in _legacySpellPoolProviders)
    {
      var result = provider(playerEntity);
      if (result != null)
        foreach (var guid in result)
          if (guid != 0)
          {
            if (!grouped.TryGetValue(guid, out var list))
              grouped[guid] = list = new List<SpellPoolEntry>();
            list.Add(new SpellPoolEntry { PrefabGuid = guid });
          }
    }

    foreach (var provider in _spellPoolEntryProviders)
    {
      var result = provider(playerEntity);
      if (result != null)
        foreach (var entry in result)
          if (entry.PrefabGuid != 0)
          {
            if (!grouped.TryGetValue(entry.PrefabGuid, out var list))
              grouped[entry.PrefabGuid] = list = new List<SpellPoolEntry>();
            list.Add(entry);
          }
    }

    // Fold any duplicates for the same GUID into one entry. AllowedSlots is the union of every
    // entry (a slot is assignable if any provider allows it); RestrictedSlots is the intersection
    // (a slot is excluded only if every provider excludes it). The last entry supplies the alias.
    foreach (var guid in grouped.Keys)
    {
      var entries = grouped[guid];
      if (entries.Count <= 1) continue;

      var last = entries[entries.Count - 1];
      var merged = new SpellPoolEntry
      {
        PrefabGuid = last.PrefabGuid,
        Alias = last.Alias
      };
      var allowed = entries
        .Where(e => e.AllowedSlots is { Length: > 0 })
        .SelectMany(e => e.AllowedSlots)
        .Distinct()
        .OrderBy(s => s)
        .ToArray();
      var restricted = entries
        .Where(e => e.RestrictedSlots is { Length: > 0 })
        .Select(e => e.RestrictedSlots)
        .DefaultIfEmpty(Array.Empty<int>())
        .Aggregate((a, b) => a.Intersect(b).ToArray())
        .OrderBy(s => s)
        .ToArray();

      merged.AllowedSlots = allowed.Length > 0 ? allowed : null;
      merged.RestrictedSlots = restricted.Length > 0 ? restricted : null;
      grouped[guid][0] = merged;
    }

    // Emit exactly one entry per GUID (the surviving merged entry).
    return grouped.Values.Select(list => list[0]).ToList();
  }

  /// <summary>
  /// Get all spells available to a player as raw GUIDs. Backward-compatible wrapper.
  /// </summary>
  public static List<int> GetAvailableSpells(Entity playerEntity)
  {
    return GetAvailableSpellEntries(playerEntity).Select(e => e.PrefabGuid).ToList();
  }

  /// <summary>
  /// Check if a specific spell is available to a player from any registered provider.
  /// </summary>
  public static bool HasAvailableSpell(Entity playerEntity, int spellPrefabGuid)
  {
    if (spellPrefabGuid == 0) return false;

    foreach (var provider in _legacySpellPoolProviders)
    {
      var result = provider(playerEntity);
      if (result != null && result.Contains(spellPrefabGuid))
        return true;
    }

    foreach (var provider in _spellPoolEntryProviders)
    {
      var result = provider(playerEntity);
      if (result != null && result.Any(e => e.PrefabGuid == spellPrefabGuid))
        return true;
    }

    return false;
  }

  /// <summary>
  /// Resolve a spell identifier string to a PrefabGUID using available spell pool entries
  /// and PrefabGUIDs reflection. Tries: direct int parse, exact alias match, exact name match,
  /// then fuzzy contains match. Returns null if no match found.
  /// </summary>
  public static int? ResolveSpellIdentifier(Entity playerEntity, string identifier)
  {
    if (string.IsNullOrWhiteSpace(identifier)) return null;

    // 1. Try direct int parse
    if (int.TryParse(identifier, out int guid))
      return guid;

    var lowerId = identifier.ToLowerInvariant();
    var entries = GetAvailableSpellEntries(playerEntity);

    // 2. Exact alias match
    var exactAlias = entries.FirstOrDefault(e =>
      !string.IsNullOrEmpty(e.Alias) && string.Equals(e.Alias, identifier, StringComparison.OrdinalIgnoreCase));
    if (exactAlias != null) return exactAlias.PrefabGuid;

    // 3. Exact name match via PrefabGUIDs reflection
    var allGuids = PrefabGUIDsExtensions.GetAllPrefabGuidsAsDictionary();
    foreach (var kvp in allGuids)
    {
      if (string.Equals(kvp.Key, identifier, StringComparison.OrdinalIgnoreCase))
        return kvp.Value.GuidHash;
    }

    // 4. Fuzzy match — collect all candidates
    var candidates = new List<(string label, int guid)>();

    foreach (var entry in entries)
    {
      if (!string.IsNullOrEmpty(entry.Alias) && entry.Alias.ToLowerInvariant().Contains(lowerId))
        candidates.Add((entry.Alias, entry.PrefabGuid));
    }

    foreach (var kvp in allGuids)
    {
      if (kvp.Key.ToLowerInvariant().Contains(lowerId))
        candidates.Add((kvp.Key, kvp.Value.GuidHash));
    }

    if (candidates.Count == 1)
      return candidates[0].guid;

    return null;
  }

  // --- Utility ---

  public static bool TryGetStandardizedWeaponCategory(string input, out string standardizedCategory)
    => AbilityService.TryGetStandardizedWeaponCategory(input, out standardizedCategory);

  public static string GetEquippedWeaponCategory(Entity playerEntity)
    => PlayerService.GetEquippedWeaponCategory(playerEntity);

  // --- Equipped ability queries ---

  public static PrefabGUID GetEquippedAbilityPrefabGuid(Entity playerEntity, AbilityTypeEnum targetSlot)
    => AbilityService.GetEquippedAbilityPrefabGuid(playerEntity, targetSlot);

  // --- Casting ---

  public static void CastAbility(Entity casterEntity, PrefabGUID abilityGroupPrefab)
    => AbilityService.CastAbility(casterEntity, abilityGroupPrefab);

  // --- Item helpers ---

  public static Entity GetHeldWeaponEntity(Entity playerEntity)
    => ItemService.GetHeldWeaponEntity(playerEntity);

  // --- Slot resolution ---

  public static bool TryResolvePlacementId(string input, out int placementId)
    => AbilityService.TryResolvePlacementId(input, out placementId);

  public static string GetValidPlacementIdMessage()
    => AbilityService.GetValidPlacementIdMessage();
}
