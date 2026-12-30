using System.Reflection;
using EFT;
using EFT.Interactive;
using EFT.UI;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace RandomEncounters.World;

public sealed class Prompt
{
    private const float Height = 0.6f;
    private const float Radius = 0.7f;

    private readonly GameObject _target;

    public Prompt(GameWorld world, Vector3 position, string text, Action<Player> run, Func<Player, bool> enabled, Player player)
    {
        _target = new GameObject("RandomEncounters_Prompt") { layer = LayerMask.NameToLayer("Interactive") };
        // The world takes it along when the raid ends.
        _target.transform.SetParent(world.transform);
        _target.transform.position = position + Vector3.up * Height;
        var shape = _target.AddComponent<SphereCollider>();
        shape.radius = Radius;
        // A trigger does not push anybody around, but is only found when EFT's raycasts include triggers.
        shape.isTrigger = Physics.queriesHitTriggers;
        var target = _target.AddComponent<PromptTarget>();
        (target.Text, target.Run, target.Enabled) = (text, () => run(player), () => enabled(player));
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
