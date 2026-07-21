using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using VampireCommandFramework;
using CustomAbilities.Services;

namespace CustomAbilities;

[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInDependency("gg.deca.VampireCommandFramework")]
internal class Plugin : BasePlugin
{
  internal static Plugin Instance { get; private set; }

  Harmony _harmony;

  public static Harmony Harmony => Instance._harmony;
  public static bool IsServer { get; private set; }

  public static ManualLogSource LogInstance => Instance.Log;
  public static bool Initialized { get; internal set; }

  static ConfigEntry<bool> _blockJewelableAbilitiesOnItems;
  static ConfigEntry<bool> _devMode;

  public static bool BlockJewelableAbilitiesOnItems => _blockJewelableAbilitiesOnItems.Value;
  public static bool DevMode => _devMode.Value;

  static ConfigEntry<bool> _treatFishingPoleAsUnarmed;
  static ConfigEntry<string> _spellAssignAllowedSlots;
  static ConfigEntry<string> _spellAssignAllowedCategories;

  internal static bool TreatFishingPoleAsUnarmed => _treatFishingPoleAsUnarmed.Value;
  internal static HashSet<int> SpellAssignAllowedSlots { get; private set; } = new() { 0, 1, 2, 3, 4, 5, 6 };
  internal static List<string> SpellAssignAllowedCategories { get; private set; } = new();

  public override void Load()
  {
    Instance = this;

    IsServer = Application.productName == "VRisingServer";

    if (!IsServer)
    {
      Core.Log.LogWarning("This plugin is intended to run on the server only. It will not function correctly on the client.");
      return;
    }
    _harmony = Harmony.CreateAndPatchAll(Assembly.GetExecutingAssembly());

    InitConfig();

    CommandRegistry.RegisterAll();

    Log.LogInfo($"{MyPluginInfo.PLUGIN_NAME} v{MyPluginInfo.PLUGIN_VERSION} loaded successfully!");
  }

  void InitConfig()
  {
    _blockJewelableAbilitiesOnItems = Config.Bind("General", "BlockJewelableAbilitiesOnItems", true, "Prevent jewelable abilities (spell school abilities) from being set on items/weapons.");
    _devMode = Config.Bind("General", "DevMode", false, "Enable development mode with additional logging/debugging features");

    _treatFishingPoleAsUnarmed = Config.Bind("HelperCommands", "TreatFishingPoleAsUnarmed", true, "When enabled, the set primary/secondary and clear primary/secondary helper commands also apply to the FishingPole weapon category. Disable to treat FishingPole as an independent weapon.");

    _spellAssignAllowedSlots = Config.Bind("SpellAssign", "AllowedSlots", "0,1,2,3,4,5,6", "Comma-separated list of slot IDs that players can assign spells to via .abilities spell assign. Valid IDs: 0=Attack, 1=Q, 2=E, 3=Dash, 4=Spell1, 5=Spell2, 6=Ultimate");
    _spellAssignAllowedCategories = Config.Bind("SpellAssign", "AllowedCategories", "all", "Comma-separated list of weapon categories that spell assign applies to, or 'all' for all categories. Valid: Unarmed, Axe, Claws, Crossbow, Daggers, FishingPole, GreatSword, Longbow, Mace, Pistols, Reaper, Slashers, Spear, Sword, TwinBlades, Whip");

    SpellAssignAllowedSlots = ParseSlotList(_spellAssignAllowedSlots.Value);
    SpellAssignAllowedCategories = ParseCategoryList(_spellAssignAllowedCategories.Value);
  }

  public override bool Unload()
  {
    _harmony.UnpatchSelf();

    if (IsServer)
    {
      PlayerDataService.FlushSaveToDisk();
      ItemDataService.FlushSaveToDisk();
    }

    return true;
  }

  static HashSet<int> ParseSlotList(string raw)
  {
    if (string.IsNullOrWhiteSpace(raw)) return new() { 0, 1, 2, 3, 4, 5, 6 };

    var result = new HashSet<int>();
    foreach (var part in raw.Split(','))
    {
      var trimmed = part.Trim();
      if (int.TryParse(trimmed, out int id) && id >= 0 && id <= 6)
      {
        result.Add(id);
      }
      else
      {
        LogInstance.LogWarning($"SpellAssign AllowedSlots: ignoring invalid entry '{trimmed}'. Must be an integer 0-6.");
      }
    }

    if (result.Count == 0)
    {
      LogInstance.LogWarning("SpellAssign AllowedSlots: no valid slots configured, defaulting to all slots.");
      return new() { 0, 1, 2, 3, 4, 5, 6 };
    }

    return result;
  }

  static List<string> ParseCategoryList(string raw)
  {
    if (string.IsNullOrWhiteSpace(raw)) return new List<string>(AbilityService.weaponCategories);

    if (raw.Trim().Equals("all", System.StringComparison.OrdinalIgnoreCase))
      return new List<string>(AbilityService.weaponCategories);

    var knownSet = new HashSet<string>(AbilityService.weaponCategories, System.StringComparer.OrdinalIgnoreCase);
    var result = new List<string>();
    foreach (var part in raw.Split(','))
    {
      var trimmed = part.Trim();
      if (string.IsNullOrWhiteSpace(trimmed)) continue;

      if (knownSet.Contains(trimmed))
      {
        var standardized = AbilityService.weaponCategories.First(c => string.Equals(c, trimmed, System.StringComparison.OrdinalIgnoreCase));
        result.Add(standardized);
      }
      else
      {
        LogInstance.LogWarning($"SpellAssign AllowedCategories: ignoring unknown category '{trimmed}'. Valid: {string.Join(", ", AbilityService.weaponCategories)}");
      }
    }

    if (result.Count == 0)
    {
      LogInstance.LogWarning("SpellAssign AllowedCategories: no valid categories configured, defaulting to all categories.");
      return new List<string>(AbilityService.weaponCategories);
    }

    return result;
  }
}
