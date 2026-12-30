using BepInEx.Logging;
using Comfort.Common;
using EFT;
using EFT.Communications;
using RandomEncounters.Framework;
using RandomEncounters.Pure;
using RandomEncounters.Scenarios;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters;

public sealed class Director
{
    private const int Attempts = 16;
    private const float RehearsalFrom = 45f;
    private const float RehearsalReach = 150f;
    private const float RehearsalSpacing = 20f;
    private readonly Settings _settings;
    private readonly ManualLogSource _log;
    private readonly List<Encounter> _playing = new();
    private Stage? _stage;
    private bool _staging;

    public Director(Settings settings, ManualLogSource log)
    {
        _settings = settings;
        _log = log;
    }

    public void OnRaidStart(RaidScope raid)
    {
        _playing.Clear();
        if (raid.IsHideout || !_settings.Enabled || MapRules.Excluded(raid.World.LocationId)) return;
        var ending = new CancellationTokenSource();
        raid.OnEnd(() =>
        {
            ending.Cancel();
            _stage = null;
            _playing.Clear();
            Actor.Clear();
            Puppet.Clear();
        });
        _ = GuardAsync(() => RunAsync(raid, ending.Token));
    }

    public void Tick(float deltaTime)
    {
        for (var i = _playing.Count - 1; i >= 0; i--)
        {
            var encounter = _playing[i];
            try
            {
                if (encounter.Tick()) continue;
            }
            catch (Exception exception)
            {
                _log.LogError($"RE_TICK_FAILED {encounter.GetType().Name} {exception}");
                Release(encounter.Actors);
            }
            _playing.RemoveAt(i);
            encounter.End();
        }
        if (_stage is { } stage && !_staging && _settings.StageNow) _ = GuardAsync(() => RehearseAsync(stage));
    }

    // Without a scene nobody would ever let them go, so one failure must not keep the others.
    private void Release(List<Actor> actors)
    {
        foreach (var actor in actors)
        {
            try { actor.Release(); }
            catch (Exception exception) { _log.LogError($"RE_RELEASE_FAILED {exception}"); }
        }
    }

    private async Task GuardAsync(Func<Task> stageAsync)
    {
        _staging = true;
        try { await stageAsync(); }
        catch (OperationCanceledException) { }
        catch (Exception exception) { _log.LogError($"RE_FAILED {exception}"); }
        finally { _staging = false; }
    }

    private async Task RunAsync(RaidScope raid, CancellationToken token)
    {
        var game = await GameStartedAsync(token);
        var world = raid.World;
        var rules = MapRules.For(world.LocationId);
        var random = new System.Random();
        var survey = await Survey.ScanAsync(world, game.BotsController.CoversData, rules, random, token);
        var hour = game.GameDateTime.Calculate().Hour;
        DebugLog.Write("RE_SURVEY", ("map", world.LocationId), ("rooms", survey.Count(SpotKind.Room)), ("open", survey.Count(SpotKind.Open)),
            ("other", survey.Count(SpotKind.Other)), ("safes", survey.Count(SpotKind.Safe)), ("hour", hour));

        await LoadClipsAsync(raid, token);
        var props = new Props(world, random, token);
        raid.OnEnd(props.Clear);
        var stage = new Stage(world, raid.MainPlayer, survey, new Cast(world, game.BotsController, props, _log, token), props, new Marks(random), random,
            _settings.Nearby, rules.Dark(hour), _log, token);
        _stage = stage;
        if (_settings.Force != ScenarioId.None) await TryStageAsync(stage, _settings.Force);
        else await StageDrawnAsync(stage);
    }

    private async Task RehearseAsync(Stage stage)
    {
        var id = _settings.Force != ScenarioId.None ? _settings.Force : ScenarioDeck.Draw(stage.Random.NextDouble(), stage.Dark, new HashSet<ScenarioId>());
        NotificationManager.DisplayMessageNotification($"Staging {id}...", ENotificationDurationType.Long);
        var rules = stage.Survey.Rules with { FromStart = Math.Min(stage.Survey.Rules.FromStart, RehearsalFrom), Spacing = RehearsalSpacing };
        var covers = Singleton<IBotGame>.Instance.BotsController.CoversData;
        var survey = await Survey.ScanAsync(stage.World, covers, rules, stage.Random, stage.Token, RehearsalReach);
        foreach (var place in stage.Survey.Taken) survey.Take(place);

        var rehearsal = stage with { Survey = survey, Nearest = true };
        _stage = rehearsal;
        var spot = await TryStageAsync(rehearsal, id);
        NotificationManager.DisplayMessageNotification(spot == null
            ? $"No place for {id} within {RehearsalReach:0} m"
            : $"{id}: {stage.DistanceTo(spot.Position):0} m, {ClockFace(stage.Player, spot.Position)} o'clock", ENotificationDurationType.Long);
    }

    private static int ClockFace(Player player, Vector3 place)
    {
        var look = player.LookDirection;
        var way = place - player.Position;
        var hour = Mathf.RoundToInt((Mathf.Atan2(way.x, way.z) - Mathf.Atan2(look.x, look.z)) * Mathf.Rad2Deg / 30f);
        return (hour + 23) % 12 + 1;
    }

    private async Task StageDrawnAsync(Stage stage)
    {
        var used = new HashSet<ScenarioId>();
        for (var slot = Math.Min(_settings.PerRaid, stage.Survey.Rules.MaxEncounters); slot > 0; slot--)
        {
            if (stage.Random.NextDouble() >= _settings.Chance) continue;
            ScenarioId id;
            do
            {
                id = ScenarioDeck.Draw(stage.Random.NextDouble(), stage.Dark, used);
                used.Add(id);
            } while (id != ScenarioId.None && await TryStageAsync(stage, id) == null);
        }
    }

    private async Task LoadClipsAsync(RaidScope raid, CancellationToken token)
    {
        Action unload;
        try
        {
            (unload, var missing) = await BodyClip.LoadAsync();
            if (missing.Length > 0) _log.LogWarning($"RE_NO_CLIPS missing: {missing}");
        }
        catch (Exception exception)
        {
            _log.LogWarning($"RE_NO_CLIPS bots keep the game's own poses: {exception}");
            token.ThrowIfCancellationRequested();
            return;
        }
        // The raid may have ended meanwhile, and then its scope no longer cleans up.
        if (token.IsCancellationRequested) unload();
        else raid.OnEnd(unload);
        token.ThrowIfCancellationRequested();
    }

    private static async Task<IBotGame> GameStartedAsync(CancellationToken token)
    {
        while (true)
        {
            if (Singleton<IBotGame>.Instantiated)
            {
                var game = Singleton<IBotGame>.Instance;
                if (game.Status == GameStatus.Started && game.BotsController?.BotSpawner?._botCreator is { StartProfilesLoaded: true }) return game;
            }
            await Frame.NextAsync(token);
        }
    }

    private async Task<Spot?> TryStageAsync(Stage stage, ScenarioId id)
    {
        var (places, stageAsync) = Playbook.Find(id);
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var spot = stage.Survey.Choose(stage.Player.Position, stage.Nearest, places);
            if (spot == null) break;
            try
            {
                var place = spot;
                if (Playbook.Room(id) is > 0f and var room)
                    place = spot with { Position = Geometry.Clearing(spot.Position, room) ?? throw new StagingException("too cramped") };
                var encounter = await stageAsync(stage, place);
                stage.Token.ThrowIfCancellationRequested();
                stage.Survey.Take(place.Position);
                encounter.Actors = stage.Cast.TakeActors();
                _playing.Add(encounter);
                DebugLog.Write("RE_STAGED", ("scenario", id), ("position", place.Position.ToString()), ("route", spot.Route));
                return place;
            }
            catch (StagingException exception)
            {
                DebugLog.Write("RE_RETRY", ("scenario", id), ("reason", exception.Message));
                stage.Survey.Reject(spot);
                await Frame.NextAsync(stage.Token);
            }
            catch (Exception exception) when (!stage.Token.IsCancellationRequested)
            {
                Release(stage.Cast.TakeActors());
                if (exception is OperationCanceledException) throw;
                _log.LogError($"RE_FAILED {id} {exception}");
                stage.Survey.Reject(spot);
                return null;
            }
        }
        DebugLog.Write("RE_NO_PLACE", ("scenario", id), ("left", places.Sum(stage.Survey.Count)));
        return null;
    }
}
