using System.Reflection;
using EFT;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace RandomEncounters.World;

// The spawner puts every scav of a zone into one group, so two parties of scavs could never fight each other.
// Its group callback takes a struct that interop delegates refuse, so the lookup itself is patched.
public static class PartyGroups
{
    private static readonly List<Request> Requests = new();

    public static void Install() => new GroupPatch().Enable();

    public static Request Expect(BotCreationData data)
    {
        var request = new Request();
        foreach (var profile in data.Profiles) request.ProfileIds.Add(profile.Id);
        Requests.Add(request);
        return request;
    }

    public sealed class Request : IDisposable
    {
        internal readonly HashSet<string> ProfileIds = new();
        public BotsGroup? Group { get; internal set; }
        public void Dispose() => Requests.Remove(this);
    }

    private sealed class GroupPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(BotSpawner), nameof(BotSpawner.GetGroupAndSetEnemies));

        [PatchPrefix]
        private static bool Prefix(BotSpawner __instance, BotOwner __0, BotZone __1, ref BotsGroup __result)
        {
            if (Requests.Count == 0) return true;
            var id = __0.ProfileId;
            var request = Requests.Find(candidate => candidate.ProfileIds.Contains(id));
            if (request == null) return true;
            if (request.Group == null)
            {
                request.Group = new BotsGroup(__1, __instance.BotGame, __0, __instance._deadBodiesController, false);
                __instance.Groups.AddNoKey(request.Group, __1);
            }
            __result = request.Group;
            return false;
        }
    }
}
