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
  static ConfigEntry<bool> _blockPresetsInCombat;

  public static bool BlockJewelableAbilitiesOnItems => _blockJewelableAbilitiesOnItems.Value;
  public static bool DevMode => _devMode.Value;
  public static bool BlockPresetsInCombat => _blockPresetsInCombat.Value;

  static ConfigEntry<string> _spellAssignAllowedSlots;

  internal static HashSet<int> SpellAssignAllowedSlots { get; private set; } = new() { 0, 1, 2, 3, 4, 5, 6 };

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

    _blockPresetsInCombat = Config.Bind("General", "BlockPresetsInCombat", true, "Block using the .abilities preset save and load commands while the player has the combat (PvE) or PvP combat buff.");

    _spellAssignAllowedSlots = Config.Bind("SpellAssign", "AllowedSlots", "0,1,2,3,4,5,6", "Comma-separated list of slot IDs that players can assign spells to via .abilities spell assign. Valid IDs: 0=Attack, 1=Q, 2=E, 3=Dash, 4=Spell1, 5=Spell2, 6=Ultimate");

    SpellAssignAllowedSlots = ParseSlotList(_spellAssignAllowedSlots.Value);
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


}
