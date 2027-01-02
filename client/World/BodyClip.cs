using Comfort.Common;
using EFT;
using UnityEngine;

namespace RandomEncounters.World;

// Yaw is where the body faces inside the clip. Flat clips lie on the ground and follow its slope. In lively ones the head may turn.
public sealed record BodyClip(string Name, float Yaw, bool Flat = false, bool Lively = false)
{
    private const string Poses = "assets/content/characters/animations/character_animations.bundle";
    private const string Controllers = "assets/content/characters/controllers/player_anim_controller.bundle";

    // The prayer is made for people who stand. It bows with the hands in front and then raises them, so one moment of it is held for those on their knees.
    public static readonly BodyClip Praying = new("cultist_pray", 0f);
    public static readonly BodyClip Kneeling = new("kneeling", 0f) { Source = "cultist_pray", Kneels = true, Moment = 0.5f };
    public static readonly BodyClip Surrendering = new("surrendering", 0f) { Source = "cultist_pray", Kneels = true, Moment = 1.25f };
    public static readonly BodyClip AgainstWall = new("Back_Wall_backpack", 0f, Lively: true);
    // Made for the passengers of the BTR.
    public static readonly BodyClip Seated = new("BTR_Loop", 180f, Lively: true) { Rise = 1.02f, SeatHeight = 0.34f };
    public static readonly BodyClip Slumped = new("Back_Wall", 0f);
    public static readonly BodyClip OnBack = new("Floor_1", 0f, true);
    public static readonly BodyClip OnSide = new("Floor_1_backpack", 0f, true);
    public static readonly BodyClip OnFront = new("Floor_2", 180f, true);
    public static readonly BodyClip Sprawled = new("Floor_2_backpack", 180f, true);

    private static readonly BodyClip[] All = { Praying, Kneeling, Surrendering, AgainstWall, Seated, Slumped, OnBack, OnSide, OnFront, Sprawled };
    private static readonly Dictionary<string, AnimationClip> Loaded = new();

    // Height of the seat surface inside the clip, and the seat height at which its feet touch the floor.
    public float Rise { get; init; }
    public float SeatHeight { get; init; }
    // The name EFT gave the clip.
    public string Source { get; init; } = Name;
    public bool Kneels { get; init; }
    public float? Moment { get; init; }
    public AnimationClip? Asset => Loaded.TryGetValue(Source, out var clip) && clip != null ? clip : null;

    public static BodyClip? Find(string name) => Array.Find(All, clip => clip.Name == name);

    public static async Task<(Action Unload, string Missing)> LoadAsync()
    {
        var bundles = Singleton<ObjectsFactory>.Instance.EasyAssets.System;
        var poses = bundles.Retain(Poses, null!);
        var controllers = bundles.Retain(Controllers, null!);
        var wanted = new HashSet<string>();
        foreach (var clip in All) wanted.Add(clip.Source);
        try
        {
            await poses.LoadingJob;
            await controllers.LoadingJob;
            foreach (var asset in bundles.GetNode(Poses).Data.Assets)
            {
                if (wanted.Contains(asset.name) && asset is AnimationClip clip) Keep(clip);
            }
            // The clips of a controller are not listed as assets of their bundle, but they are in memory with it.
            if (wanted.Count > 0)
                foreach (var clip in Resources.FindObjectsOfTypeAll<AnimationClip>()) Keep(clip);
        }
        catch
        {
            Unload();
            throw;
        }
        return (Unload, string.Join(", ", wanted));

        void Keep(AnimationClip clip)
        {
            if (wanted.Remove(clip.name)) Loaded[clip.name] = clip;
        }

        void Unload()
        {
            Loaded.Clear();
            poses.Release();
            controllers.Release();
        }
    }
}
