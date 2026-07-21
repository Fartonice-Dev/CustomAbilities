using System.Linq;
using CustomAbilities.Services;
using System.Text;
using VampireCommandFramework;
using Unity.Entities;
using Stunlock.Core;
using ProjectM;
using CustomAbilities.Resources;

namespace CustomAbilities.Commands;

[CommandGroup("abilities", "ab")]
internal static class AbilityCommands
{
  [Command("set primary", "set q", description: "Set your currently selected R spell to Q", adminOnly: false)]
  public static void SetSpellsCommand(ChatCommandContext ctx)
  {
    Entity playerEntity = ctx.Event.SenderCharacterEntity;

    PrefabGUID spellPrefabGuid = AbilityService.GetEquippedAbilityPrefabGuid(playerEntity, AbilityTypeEnum.SpellSlot1);
    string warningMessage;
    AbilityService.SetAbility(playerEntity, AbilityTypeEnum.Secondary, spellPrefabGuid, AbilityService.CATEGORY_UNARMED, out warningMessage);
    if (Plugin.TreatFishingPoleAsUnarmed)
      AbilityService.SetAbility(playerEntity, AbilityTypeEnum.Secondary, spellPrefabGuid, AbilityService.CATEGORY_FISHING_POLE, out warningMessage);
    string prefabName = PrefabGUIDsExtensions.GetPrefabGUIDName(spellPrefabGuid);
    string replyMessage = warningMessage != null ? $"{warningMessage} Set Q to {prefabName}. Swap weapons to update your UI." : $"Set Q to {prefabName}. Swap weapons to update your UI.";
    ctx.Reply(replyMessage);
  }

  [Command("set secondary", "set e", description: "Set your currently selected C spell to E", adminOnly: false)]
  public static void SetSecondarySpellCommand(ChatCommandContext ctx)
  {
    Entity playerEntity = ctx.Event.SenderCharacterEntity;

    PrefabGUID spellPrefabGuid = AbilityService.GetEquippedAbilityPrefabGuid(playerEntity, AbilityTypeEnum.SpellSlot2);
    string warningMessage;
    AbilityService.SetAbility(playerEntity, AbilityTypeEnum.Power, spellPrefabGuid, AbilityService.CATEGORY_UNARMED, out warningMessage);
    if (Plugin.TreatFishingPoleAsUnarmed)
      AbilityService.SetAbility(playerEntity, AbilityTypeEnum.Power, spellPrefabGuid, AbilityService.CATEGORY_FISHING_POLE, out warningMessage);
    string prefabName = PrefabGUIDsExtensions.GetPrefabGUIDName(spellPrefabGuid);
    string replyMessage = warningMessage != null ? $"{warningMessage} Set E to {prefabName}. Swap weapons to update your UI." : $"Set E to {prefabName}. Swap weapons to update your UI.";
    ctx.Reply(replyMessage);
  }

  [Command("clear primary", "clear q", description: "Clear the Q ability slot", adminOnly: false)]
  public static void ClearPrimaryAbilityCommand(ChatCommandContext ctx)
  {
    Entity playerEntity = ctx.Event.SenderCharacterEntity;

    AbilityService.ClearAbilitySlot(playerEntity, AbilityTypeEnum.Secondary, AbilityService.CATEGORY_UNARMED);
    if (Plugin.TreatFishingPoleAsUnarmed)
      AbilityService.ClearAbilitySlot(playerEntity, AbilityTypeEnum.Secondary, AbilityService.CATEGORY_FISHING_POLE);
    ctx.Reply($"Cleared Q ability slot. Swap weapons to update your UI.");
  }

  [Command("clear secondary", "clear e", description: "Clear the E ability slot", adminOnly: false)]
  public static void ClearSecondaryAbilityCommand(ChatCommandContext ctx)
  {
    Entity playerEntity = ctx.Event.SenderCharacterEntity;

    AbilityService.ClearAbilitySlot(playerEntity, AbilityTypeEnum.Power, AbilityService.CATEGORY_UNARMED);
    if (Plugin.TreatFishingPoleAsUnarmed)
      AbilityService.ClearAbilitySlot(playerEntity, AbilityTypeEnum.Power, AbilityService.CATEGORY_FISHING_POLE);
    ctx.Reply($"Cleared E ability slot. Swap weapons to update your UI.");
  }

  [Command("set", "as", description: "Set an ability to a slot", adminOnly: true)]
  public static void SetAbilityCommand(ChatCommandContext ctx, int placementId, int prefabGuid, string playerName = null, string weaponCategory = null)
  {
    if (string.IsNullOrEmpty(playerName))
      playerName = ctx.Event.SenderCharacterEntity.GetUser().CharacterName.ToString();

    if (string.IsNullOrEmpty(weaponCategory))
      weaponCategory = PlayerService.GetEquippedWeaponCategory(ctx.Event.SenderCharacterEntity);
    else
      AbilityService.TryGetStandardizedWeaponCategory(weaponCategory, out weaponCategory);

    CommandResult result = AbilityService.SetAbilityCommand(placementId, prefabGuid, playerName, weaponCategory);
    ctx.Reply(result.Message);
  }

  [Command("clear", "ac", description: "Clear an ability slot", adminOnly: true)]
  public static void ClearAbilitySlotCommand(ChatCommandContext ctx, int placementId, string playerName = null, string weaponCategory = null)
  {
    if (string.IsNullOrEmpty(playerName))
      playerName = ctx.Event.SenderCharacterEntity.GetUser().CharacterName.ToString();

    if (string.IsNullOrEmpty(weaponCategory))
      weaponCategory = PlayerService.GetEquippedWeaponCategory(ctx.Event.SenderCharacterEntity);
    else
      AbilityService.TryGetStandardizedWeaponCategory(weaponCategory, out weaponCategory);

    CommandResult result = AbilityService.ClearAbilitySlotCommand(placementId, playerName, weaponCategory);
    ctx.Reply(result.Message);
  }

  [Command("clearall", "aca", description: "Clear all ability slots", adminOnly: true)]
  public static void ClearAllAbilitySlotsCommand(ChatCommandContext ctx, string playerName = null, string weaponCategory = null)
  {
    if (string.IsNullOrEmpty(playerName))
      playerName = ctx.Event.SenderCharacterEntity.GetUser().CharacterName.ToString();

    if (string.IsNullOrEmpty(weaponCategory))
      weaponCategory = PlayerService.GetEquippedWeaponCategory(ctx.Event.SenderCharacterEntity);
    else
      AbilityService.TryGetStandardizedWeaponCategory(weaponCategory, out weaponCategory);

    CommandResult result = AbilityService.ClearAllAbilitySlotsCommand(playerName, weaponCategory);
    ctx.Reply(result.Message);
  }

  [Command("cast", null, description: "Cast an ability by prefab GUID", adminOnly: true)]
  public static void CastAbilityCommand(ChatCommandContext ctx, int prefabGuid)
  {
    Entity playerEntity = ctx.Event.SenderCharacterEntity;

    PrefabGUID abilityPrefabGuid = new PrefabGUID(prefabGuid);
    AbilityService.CastAbility(playerEntity, abilityPrefabGuid);
    string prefabName = PrefabGUIDsExtensions.GetPrefabGUIDName(abilityPrefabGuid);
    ctx.Reply($"Casting ability {prefabName}.");
  }

  [Command("spell list", "spl", description: "List available spells (optionally for another player as admin)", adminOnly: false)]
  public static void SpellListCommand(ChatCommandContext ctx, string playerName = null)
  {
    Entity playerEntity;
    string displayName;

    if (string.IsNullOrEmpty(playerName))
    {
      playerEntity = ctx.Event.SenderCharacterEntity;
      displayName = "You";
    }
    else
    {
      if (!ctx.Event.User.IsAdmin)
      {
        ctx.Reply("Only admins can view another player's spell pool.");
        return;
      }

      if (!EntityService.TryFindPlayer(playerName, out Entity targetEntity, out _))
      {
        ctx.Reply($"Could not find player '{playerName}'.");
        return;
      }

      playerEntity = targetEntity;
      displayName = playerName;
    }

    var entries = AbilityAPI.GetAvailableSpellEntries(playerEntity);

    if (entries.Count == 0)
    {
      ctx.Reply(string.IsNullOrEmpty(playerName) ? "You have no spells available." : $"{playerName} has no spells available.");
      return;
    }

    var nameLookup = PrefabGUIDsExtensions.GetAllPrefabGuidsAsDictionary();
    var guidToName = nameLookup.ToDictionary(kvp => kvp.Value.GuidHash, kvp => kvp.Key);

    var sb = new StringBuilder(string.IsNullOrEmpty(playerName) ? "Available spells:\n" : $"Spell pool for {playerName}:\n");
    foreach (var entry in entries)
    {
      guidToName.TryGetValue(entry.PrefabGuid, out string name);
      string display = entry.Alias ?? name ?? entry.PrefabGuid.ToString();
      sb.AppendLine($"  <color=yellow>{display}</color>");
    }

    ctx.Reply(sb.ToString());
  }

  [Command("spell assign", "spa", description: "Assign a spell from your pool to a slot", adminOnly: false)]
  public static void SpellAssignCommand(ChatCommandContext ctx, int placementId, string spellIdentifier)
  {
    Entity playerEntity = ctx.Event.SenderCharacterEntity;

    int? resolved = AbilityAPI.ResolveSpellIdentifier(playerEntity, spellIdentifier);
    if (resolved == null)
    {
      ctx.Reply($"Could not find a spell matching \"{spellIdentifier}\". Use <color=white>.abilities spell list</color> to see available spells.");
      return;
    }

    CommandResult result = AbilityService.SpellAssignCommand(placementId, resolved.Value, playerEntity);
    ctx.Reply(result.Message);
  }

  [Command("spell unassign", "spu", description: "Clear a spell from a slot", adminOnly: false)]
  public static void SpellUnassignCommand(ChatCommandContext ctx, int placementId)
  {
    Entity playerEntity = ctx.Event.SenderCharacterEntity;
    CommandResult result = AbilityService.SpellUnassignCommand(placementId, playerEntity);
    ctx.Reply(result.Message);
  }

}
