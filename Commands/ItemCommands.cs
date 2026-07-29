using CustomAbilities.Services;
using VampireCommandFramework;
using Unity.Entities;
using Stunlock.Core;

namespace CustomAbilities.Commands;

[CommandGroup("abilities", "ab")]
internal static class ItemCommands
{
  [Command("item set", "ias", description: "Set abilities on the currently held item", adminOnly: true)]
  public static void SetItemAbilitiesCommand(ChatCommandContext ctx, string placementId, int prefabGUID)
  {
    if (!AbilityService.TryResolvePlacementId(placementId, out int resolvedId))
    {
      ctx.Reply(AbilityService.GetValidPlacementIdMessage());
      return;
    }

    if (!AbilityService.PlacementIdToAbilityType.TryGetValue(resolvedId, out var slot))
    {
      ctx.Reply(AbilityService.GetValidPlacementIdMessage());
      return;
    }

    Entity playerEntity = ctx.Event.SenderCharacterEntity;
    Entity heldItemEntity = ItemService.GetHeldWeaponEntity(playerEntity);
    if (heldItemEntity == Entity.Null)
    {
      ctx.Reply("You are not holding any item.");
      return;
    }

    string reason;
    if (AbilityService.SetItemAbility(heldItemEntity, slot, new PrefabGUID(prefabGUID), out reason))
    {
      Core.StartCoroutine(AbilityService.RefreshEquipBuff(playerEntity));
      ctx.Reply($"Set ability {prefabGUID} on held item in slot {placementId}.");
    }
    else
    {
      ctx.Reply($"Failed to set ability: {reason}");
    }
  }

  [Command("item clear", "iac", description: "Clear abilities on the currently held item", adminOnly: true)]
  public static void ClearItemAbilitiesCommand(ChatCommandContext ctx, string placementId)
  {
    if (!AbilityService.TryResolvePlacementId(placementId, out int resolvedId))
    {
      ctx.Reply(AbilityService.GetValidPlacementIdMessage());
      return;
    }

    if (!AbilityService.PlacementIdToAbilityType.TryGetValue(resolvedId, out var slot))
    {
      ctx.Reply(AbilityService.GetValidPlacementIdMessage());
      return;
    }

    Entity playerEntity = ctx.Event.SenderCharacterEntity;
    Entity heldItemEntity = ItemService.GetHeldWeaponEntity(playerEntity);
    if (heldItemEntity == Entity.Null)
    {
      ctx.Reply("You are not holding any item.");
      return;
    }

    AbilityService.ClearItemAbility(heldItemEntity, slot);
    Core.StartCoroutine(AbilityService.RefreshEquipBuff(playerEntity));
    ctx.Reply($"Cleared ability on held item in slot {placementId}.");
  }

  [Command("item clearall", "iaca", description: "Clear all abilities on the currently held item", adminOnly: true)]
  public static void ClearAllItemAbilitiesCommand(ChatCommandContext ctx)
  {
    Entity playerEntity = ctx.Event.SenderCharacterEntity;
    Entity heldItemEntity = ItemService.GetHeldWeaponEntity(playerEntity);
    if (heldItemEntity == Entity.Null)
    {
      ctx.Reply("You are not holding any item.");
      return;
    }

    AbilityService.ClearAllItemAbilities(heldItemEntity);
    Core.StartCoroutine(AbilityService.RefreshEquipBuff(playerEntity));
    ctx.Reply("Cleared all abilities on held item.");
  }
}