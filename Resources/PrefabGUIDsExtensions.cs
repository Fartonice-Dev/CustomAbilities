using Stunlock.Core;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using Unity.Entities;

namespace CustomAbilities.Resources
{
  /// <summary>
  /// Extension methods for working with the PrefabGUIDs class
  /// </summary>
  public static class PrefabGUIDsExtensions
  {
    // Reverse lookup cache built once from reflection. GetPrefabGUIDName is called inside hot
    // per-frame loops (ReplaceAbilityOnSlotSystem patch, equip buff refresh) and previously
    // re-reflected over all ~23,000 static PrefabGUID fields on every call. Building the map once
    // turns each lookup into an O(1) dictionary read. First-match-wins on duplicate hashes is
    // preserved to keep behavior identical to the old reflection scan.
    private static readonly Dictionary<int, string> PrefabGuidNameByHash = BuildPrefabGuidNameMap();

    private static Dictionary<int, string> BuildPrefabGuidNameMap()
    {
      var map = new Dictionary<int, string>();
      var fields = typeof(PrefabGUIDs).GetFields(BindingFlags.Public | BindingFlags.Static);
      foreach (var fieldInfo in fields)
      {
        if (fieldInfo.FieldType != typeof(PrefabGUID) || !fieldInfo.IsInitOnly) continue;
        var value = (PrefabGUID)fieldInfo.GetValue(null);
        if (!map.ContainsKey(value.GuidHash))
        {
          map[value.GuidHash] = fieldInfo.Name;
        }
      }
      return map;
    }

    /// <summary>
    /// Gets all static readonly PrefabGUID fields defined in the PrefabGUIDs class
    /// </summary>
    public static IEnumerable<PrefabGUID> GetAllPrefabGuids()
    {
      return typeof(PrefabGUIDs)
          .GetFields(BindingFlags.Public | BindingFlags.Static)
          .Where(f => f.FieldType == typeof(PrefabGUID) && f.IsInitOnly)
          .Select(f => (PrefabGUID)f.GetValue(null));
    }

    /// <summary>
    /// Gets all static readonly PrefabGUID fields defined in the PrefabGUIDs class as a dictionary
    /// </summary>
    public static Dictionary<string, PrefabGUID> GetAllPrefabGuidsAsDictionary()
    {
      var fieldInfos = typeof(PrefabGUIDs)
          .GetFields(BindingFlags.Public | BindingFlags.Static)
          .Where(f => f.FieldType == typeof(PrefabGUID) && f.IsInitOnly);

      var result = new Dictionary<string, PrefabGUID>();
      foreach (var fieldInfo in fieldInfos)
      {
        result[fieldInfo.Name] = (PrefabGUID)fieldInfo.GetValue(null);
      }

      return result;
    }

    /// <summary>
    /// Finds a PrefabGUID by name (case sensitive)
    /// </summary>
    public static bool TryGetPrefabGUIDByName(string name, out PrefabGUID prefabGUID)
    {
      var fieldInfo = typeof(PrefabGUIDs).GetField(name, BindingFlags.Public | BindingFlags.Static);
      if (fieldInfo != null && fieldInfo.FieldType == typeof(PrefabGUID))
      {
        prefabGUID = (PrefabGUID)fieldInfo.GetValue(null);
        return true;
      }

      prefabGUID = PrefabGUID.Empty;
      return false;
    }

    /// <summary>
    /// Gets the name of a field that contains the specified PrefabGUID value
    /// </summary>
    public static string GetPrefabGUIDName(PrefabGUID prefabGUID)
    {
      return PrefabGuidNameByHash.TryGetValue(prefabGUID.GuidHash, out var name) ? name : null;
    }

    public static PrefabGUID GetPrefabGUID(Entity entity)
    {
      var entityManager = Core.EntityManager;
      PrefabGUID guid;
      try
      {
        guid = entityManager.GetComponentData<PrefabGUID>(entity);
      }
      catch
      {
        guid = new PrefabGUID(0);
      }
      return guid;
    }
  }
}
