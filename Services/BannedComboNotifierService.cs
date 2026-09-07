using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using ProjectM;
using ProjectM.Network;
using Stunlock.Core;
using CustomAbilities.Resources;

namespace CustomAbilities.Services;

internal static class BannedComboNotifierService
{
  static EntityManager EntityManager => Core.EntityManager;

  // Warn once per activation. A combo index is removed when the combo stops being
  // active, so a later re-activation warns again.
  private static readonly Dictionary<ulong, HashSet<int>> _notifiedComboIndicesBySteamId = new();

  public static void Check(Entity playerEntity, int[] finalAbilitySet)
  {
    try
    {
      var combos = Plugin.BannedAbilityCombinations;
      if (combos == null || combos.Count == 0 || finalAbilitySet == null || finalAbilitySet.Length == 0)
      {
        return;
      }

      User user = playerEntity.GetUser();
      if (user == User.Empty)
      {
        return;
      }

      var activeAbilities = new HashSet<int>(finalAbilitySet);
      activeAbilities.Remove(0);    // 0 means empty slot
      activeAbilities.Remove(-1);   // -1 means clear the slot

      ulong steamId = user.PlatformId;
      if (!_notifiedComboIndicesBySteamId.TryGetValue(steamId, out var notifiedIndices))
      {
        notifiedIndices = new HashSet<int>();
        _notifiedComboIndicesBySteamId[steamId] = notifiedIndices;
      }

      for (int i = 0; i < combos.Count; i++)
      {
        HashSet<int> combo = combos[i];
        bool isActive = combo.IsSubsetOf(activeAbilities);

        if (isActive)
        {
          if (notifiedIndices.Add(i))
          {
            SendNotification(playerEntity, user, combo);
          }
        }
        else if (notifiedIndices.Remove(i))
        {
          Core.Log.LogInfo($"[BannedComboNotifierService] Combo {i} is no longer active, re-arming notification for SteamId {steamId}.");
        }
      }
    }
    catch (Exception ex)
    {
      Core.Log.LogError($"BannedComboNotifierService Check: {ex.Message}");
    }
  }

  private static void SendNotification(Entity playerEntity, User user, HashSet<int> comboAbilities)
  {
    var names = new List<string>();
    foreach (int guidHash in comboAbilities)
    {
      string name = PrefabGUIDsExtensions.GetPrefabGUIDName(new PrefabGUID(guidHash));
      names.Add(name ?? guidHash.ToString());
    }

    string message = $"You are using a banned ability combination: {string.Join(" + ", names)}.";
    FixedString512Bytes fsMessage = message;
    ServerChatUtils.SendSystemMessageToClient(EntityManager, user, ref fsMessage);
    Core.Log.LogInfo($"[BannedComboNotifierService] Notified player {playerEntity} about banned combination [{string.Join(", ", names)}].");
  }
}