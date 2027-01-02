using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using RandomEncounters.Pure;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace RandomEncounters.World;

public sealed class Prompt
{
    private const float Height = 0.6f;
    private const float Radius = 0.7f;

    private readonly GameObject _target;

    private static Player Myself => Singleton<GameWorld>.Instance.MainPlayer;

    public Prompt(GameWorld world, PromptOn prompt, Action<string> answer)
    {
        _target = new GameObject("RandomEncounters_Prompt") { layer = LayerMask.NameToLayer("Interactive") };
        // The world takes it along when the raid ends.
        _target.transform.SetParent(world.transform);
        _target.transform.position = Geometry.ToUnity(prompt.Position) + Vector3.up * Height;
        var shape = _target.AddComponent<SphereCollider>();
        shape.radius = Radius;
        // A trigger does not push anybody around, but is only found when EFT's raycasts include triggers.
        shape.isTrigger = Physics.queriesHitTriggers;
        var target = _target.AddComponent<PromptTarget>();
        target.Text = prompt.Text;
        target.Run = () =>
        {
            if (Offer(prompt.Need) is { } item) answer(item);
        };
        target.Enabled = () => Meets(prompt.Need);
    }

    public static void Install()
    {
        // Casting to a type IL2CPP does not know throws, and the patch asks about every door before the first prompt exists.
        ClassInjector.RegisterTypeInIl2Cpp<PromptTarget>();
        new ActionsPatch().Enable();
    }

    public void Remove()
    {
        if (_target == null) return;
        // EFT keeps the text on screen when the object vanishes before it has noticed that nobody looks at it any more.
        _target.SetActive(false);
        UnityEngine.Object.Destroy(_target, 1f);
    }

    private static bool Meets(Need need) => need switch
    {
        Need.Knife => Myself.Inventory.Equipment.GetSlot(EquipmentSlot.Scabbard).ContainedItem != null,
        Need.Medkit => Medkits(Myself).Count > 0,
        _ => true,
    };

    // The id of what was handed over, or nothing at all when that did not work.
    private static string? Offer(Need need)
    {
        if (need != Need.Medkit) return "";
        var medkit = Medkits(Myself).MinBy(item => item.MedKitComponent.HpResource);
        return medkit != null && Myself.InventoryController.TryThrowItem(medkit, null!, false).Succeeded ? medkit.Id : null;
    }

    public static List<MedKit> Medkits(Player player)
    {
        var medkits = new List<MedKit>();
        var items = new Il2CppSystem.Collections.Generic.List<Item>();
        player.InventoryController.Inventory.GetPlayerItemsNonAlloc(items, EPlayerItems.Equipment);
        foreach (var item in items)
            if (item.TryCast<MedKit>() is { } medkit) medkits.Add(medkit);
        return medkits;
    }

    // EFT throws for types it does not know, so the answer has to come before its own method runs.
    private sealed class ActionsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(InteractionContextHelper), nameof(InteractionContextHelper.GetAvailableActions),
                new[] { typeof(GamePlayerOwner), typeof(IInteractive) });

        [PatchPrefix]
        private static bool Prefix(IInteractive interactive, ref AvailableInteractionState __result)
        {
            if (interactive?.TryCast<PromptTarget>() is not { } target) return true;
            __result = new AvailableInteractionState();
            __result.Actions.Add(new InteractionAction { Name = target.Text, Action = target.Run, Disabled = !target.Enabled() });
            __result.InitSelected();
            return false;
        }
    }
}

public sealed class PromptTarget : InteractableObject
{
    public PromptTarget(IntPtr pointer) : base(pointer) { }

    internal string Text = "";
    internal Action Run = null!;
    internal Func<bool> Enabled = null!;
}
