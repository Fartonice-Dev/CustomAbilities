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
    string prefabName = PrefabGUIDsExtensions.GetPrefabGUIDName(spellPrefabGuid);
    string replyMessage = warningMessage != null ? $"{warningMessage} Set E to {prefabName}. Swap weapons to update your UI." : $"Set E to {prefabName}. Swap weapons to update your UI.";
    ctx.Reply(replyMessage);
  }

  [Command("clear primary", "clear q", description: "Clear the Q ability slot", adminOnly: false)]
  public static void ClearPrimaryAbilityCommand(ChatCommandContext ctx)
  {
    Entity playerEntity = ctx.Event.SenderCharacterEntity;

    AbilityService.ClearAbilitySlot(playerEntity, AbilityTypeEnum.Secondary, AbilityService.CATEGORY_UNARMED);
    ctx.Reply($"Cleared Q ability slot. Swap weapons to update your UI.");
  }

  [Command("clear secondary", "clear e", description: "Clear the E ability slot", adminOnly: false)]
  public static void ClearSecondaryAbilityCommand(ChatCommandContext ctx)
  {
    Entity playerEntity = ctx.Event.SenderCharacterEntity;

    AbilityService.ClearAbilitySlot(playerEntity, AbilityTypeEnum.Power, AbilityService.CATEGORY_UNARMED);
    ctx.Reply($"Cleared E ability slot. Swap weapons to update your UI.");
  }

  [Command("set", "as", description: "Set an ability to a slot", adminOnly: true)]
  public static void SetAbilityCommand(ChatCommandContext ctx, string placementId, int prefabGuid, string playerName = null, string weaponCategory = null)
  {
    if (!AbilityService.TryResolvePlacementId(placementId, out int resolvedId))
    {
      ctx.Reply(AbilityService.GetValidPlacementIdMessage());
      return;
    }

    if (string.IsNullOrEmpty(playerName))
      playerName = ctx.Event.SenderCharacterEntity.GetUser().CharacterName.ToString();

    if (string.IsNullOrEmpty(weaponCategory))
      weaponCategory = PlayerService.GetEquippedWeaponCategory(ctx.Event.SenderCharacterEntity);
    else
      AbilityService.TryGetStandardizedWeaponCategory(weaponCategory, out weaponCategory);

    CommandResult result = AbilityService.SetAbilityCommand(resolvedId, prefabGuid, playerName, weaponCategory);
    ctx.Reply(result.Message);
  }

  [Command("clear", "ac", description: "Clear an ability slot", adminOnly: true)]
  public static void ClearAbilitySlotCommand(ChatCommandContext ctx, string placementId, string playerName = null, string weaponCategory = null)
  {
    if (!AbilityService.TryResolvePlacementId(placementId, out int resolvedId))
    {
      ctx.Reply(AbilityService.GetValidPlacementIdMessage());
      return;
    }

    if (string.IsNullOrEmpty(playerName))
      playerName = ctx.Event.SenderCharacterEntity.GetUser().CharacterName.ToString();

    if (string.IsNullOrEmpty(weaponCategory))
      weaponCategory = PlayerService.GetEquippedWeaponCategory(ctx.Event.SenderCharacterEntity);
    else
      AbilityService.TryGetStandardizedWeaponCategory(weaponCategory, out weaponCategory);

    CommandResult result = AbilityService.ClearAbilitySlotCommand(resolvedId, playerName, weaponCategory);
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

  [Command("spell list", "spl", description: "List available spells", adminOnly: false)]
  public static void SpellListCommand(ChatCommandContext ctx, int page = 1)
  {
    Entity playerEntity = ctx.Event.SenderCharacterEntity;

    var entries = AbilityAPI.GetAvailableSpellEntries(playerEntity);

    if (entries.Count == 0)
    {
      ctx.Reply("You have no spells available.");
      return;
    }

    var nameLookup = PrefabGUIDsExtensions.GetAllPrefabGuidsAsDictionary();
    var guidToName = nameLookup.ToDictionary(kvp => kvp.Value.GuidHash, kvp => kvp.Key);

    const int pageSize = 10;
    int totalPages = (entries.Count + pageSize - 1) / pageSize;
    page = Math.Clamp(page, 1, totalPages);

    var pageEntries = entries.Skip((page - 1) * pageSize).Take(pageSize).ToList();

    string pageLabel = totalPages > 1 ? $" (Page {page}/{totalPages})" : "";
    string header = "Available spells";
    var sb = new StringBuilder($"{header}:{pageLabel}\n");
    foreach (var entry in pageEntries)
    {
      guidToName.TryGetValue(entry.PrefabGuid, out string name);
      string display = entry.Alias ?? name ?? entry.PrefabGuid.ToString();
      sb.AppendLine($"  <color=yellow>{display}</color>");
    }

    if (totalPages > 1 && page < totalPages)
      sb.Append($"Use <color=green>.abilities spell list {page + 1}</color> for more.");
    else
      sb.Append($"Use <color=green>.abilities spell assign</color> to assign a spell to a slot.");

    ctx.Reply(sb.ToString());
  }

  [Command("spell assign", "spa", description: "Assign a spell from your pool to a slot", adminOnly: false)]
  public static void SpellAssignCommand(ChatCommandContext ctx, string placementId, string spellIdentifier)
  {
    if (!AbilityService.TryResolvePlacementId(placementId, out int resolvedId))
    {
      ctx.Reply(AbilityService.GetValidPlacementIdMessage());
      return;
    }

    Entity playerEntity = ctx.Event.SenderCharacterEntity;

    int? resolved = AbilityAPI.ResolveSpellIdentifier(playerEntity, spellIdentifier);
    if (resolved == null)
    {
      ctx.Reply($"Could not find a spell matching \"{spellIdentifier}\". Use <color=white>.abilities spell list</color> to see available spells.");
      return;
    }

    CommandResult result = AbilityService.SpellAssignCommand(resolvedId, resolved.Value, playerEntity);
    ctx.Reply(result.Message);
  }

  [Command("spell unassign", "spu", description: "Clear a spell from a slot", adminOnly: false)]
  public static void SpellUnassignCommand(ChatCommandContext ctx, string placementId)
  {
    if (!AbilityService.TryResolvePlacementId(placementId, out int resolvedId))
    {
      ctx.Reply(AbilityService.GetValidPlacementIdMessage());
      return;
    }

    Entity playerEntity = ctx.Event.SenderCharacterEntity;
    CommandResult result = AbilityService.SpellUnassignCommand(resolvedId, playerEntity);
    ctx.Reply(result.Message);
  }

  [Command("preset save", "ps", description: "Save current ability setup as a preset", adminOnly: false)]
  public static void SavePresetCommand(ChatCommandContext ctx, string name)
  {
    if (string.IsNullOrWhiteSpace(name))
    {
      ctx.Reply("Preset name cannot be empty.");
      return;
    }

    Entity playerEntity = ctx.Event.SenderCharacterEntity;
    CommandResult result = PresetService.SavePreset(playerEntity, name);
    ctx.Reply(result.Message);
  }

  [Command("preset load", "pl", description: "Load a saved preset", adminOnly: false)]
  public static void LoadPresetCommand(ChatCommandContext ctx, string name)
  {
    if (string.IsNullOrWhiteSpace(name))
    {
      ctx.Reply("Preset name cannot be empty.");
      return;
    }

    Entity playerEntity = ctx.Event.SenderCharacterEntity;
    CommandResult result = PresetService.LoadPreset(playerEntity, name);
    ctx.Reply(result.Message);
  }

  [Command("preset list", "plist", description: "List saved presets", adminOnly: false)]
  public static void ListPresetsCommand(ChatCommandContext ctx, int page = 1)
  {
    Entity playerEntity = ctx.Event.SenderCharacterEntity;
    string message = PresetService.ListPresets(playerEntity, page);
    ctx.Reply(message);
  }

  [Command("preset delete", "pd", description: "Delete a saved preset", adminOnly: false)]
  public static void DeletePresetCommand(ChatCommandContext ctx, string name)
  {
    if (string.IsNullOrWhiteSpace(name))
    {
      ctx.Reply("Preset name cannot be empty.");
      return;
    }

    Entity playerEntity = ctx.Event.SenderCharacterEntity;
    CommandResult result = PresetService.DeletePreset(playerEntity, name);
    ctx.Reply(result.Message);
  }
}
