using System.Numerics;
using RandomEncounters.Pure;

var failed = 0;
void Check(string what, bool ok) { Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {what}"); if (!ok) failed++; }

float[] Around(params float[] distances) => distances;
Check("a small closed room is a room", SpotShape.Classify(3f, Around(1, 4, 5, 4, 3, 5, 4, 1)) == SpotKind.Room);
Check("a street under open sky is open", SpotShape.Classify(40f, Around(1, 20, 40, 40, 40, 15, 2, 1)) == SpotKind.Open);
Check("a high factory hall counts as open", SpotShape.Classify(9f, Around(1, 14, 25, 30, 18, 6, 2, 1)) == SpotKind.Open);
Check("a long corridor is neither", SpotShape.Classify(3f, Around(1, 1.5f, 30, 1.5f, 1, 1.5f, 30, 12.5f)) == SpotKind.Other);
Check("a gap too tight to stand bodies in is rejected", SpotShape.Classify(3f, Around(1, 1, 1, 1, 1, 4, 1, 1)) == SpotKind.Other);

var none = new HashSet<ScenarioId>();
var drawn = Enumerable.Range(0, 10000).GroupBy(i => ScenarioDeck.Draw(i / 10000.0, true, none)).ToDictionary(g => g.Key, g => g.Count());
Check("every scenario can be drawn in the dark", drawn.Count == Enum.GetValues<ScenarioId>().Length - 1 && !drawn.ContainsKey(ScenarioId.None));
Check("cultists are very rare", drawn[ScenarioId.CultistAmbush] + drawn[ScenarioId.CultistRitual] is > 200 and < 600);
Check("cultists never come by day",
    Enumerable.Range(0, 10000).All(i => ScenarioDeck.Draw(i / 10000.0, false, none) is not (ScenarioId.CultistAmbush or ScenarioId.CultistRitual)));
var used = new HashSet<ScenarioId>();
var all = Enum.GetValues<ScenarioId>().Length - 1;
for (var i = 0; i < all; i++) used.Add(ScenarioDeck.Draw(0.999, true, used));
Check("no scenario repeats within a raid", used.Count == all);
Check("an empty deck draws nothing", ScenarioDeck.Draw(0.5, true, used) == ScenarioId.None);

Vector3[] corner = { new(0, 0, 0), new(10, 0, 0), new(10, 0, 10) };
var walked = Polyline.Walk(corner, () => 3f);
Check("a trail keeps its spacing around corners", walked.Count == 7 && Vector3.Distance(walked[4], new Vector3(10, 0, 2)) < 0.001f);
Check("a trail survives repeated corners", Polyline.Walk(new[] { corner[0], corner[0], corner[1] }, () => 3f).All(p => !float.IsNaN(p.X)));
Check("path length", Math.Abs(Polyline.Length(corner) - 20f) < 0.001f);

var picks = Enumerable.Range(0, 1000).Count(i => SpotChoice.Pick(new[] { 200f, 5f, 200f }, i / 1000.0) == 1);
Check("places on the way out are preferred but not certain", picks is > 850 and < 1000);
Check("a roll of nearly one stays in range", SpotChoice.Pick(new[] { 1f, 1f }, 0.9999999999) == 1);

Check("night wraps around midnight", MapRules.For("bigmap").Dark(23) && MapRules.For("bigmap").Dark(2) && !MapRules.For("bigmap").Dark(12));
Check("map ids are matched regardless of case", MapRules.For("TarkovStreets").FromStart == 45f && MapRules.Excluded("Sandbox_start"));
Check("story scenes and the hideout are left alone", MapRules.Excluded(null) && MapRules.Excluded("hideout") && !MapRules.Excluded("bigmap"));

HeightGrid Room(params (float X, float Z, float Width, float Depth, float Height)[] boxes)
{
    var grid = new HeightGrid(3f, 0.15f);
    for (var row = 0; row < grid.Side; row++)
        for (var column = 0; column < grid.Side; column++)
        {
            var (x, z) = ((column - grid.Half) * grid.Cell, (row - grid.Half) * grid.Cell);
            grid[column, row] = 0f;
            foreach (var box in boxes)
                if (Math.Abs(x - box.X) <= box.Width / 2f && Math.Abs(z - box.Z) <= box.Depth / 2f) grid[column, row] = MathF.Max(grid[column, row], box.Height);
        }
    return grid;
}
var sofa = Furniture.Seats(Room((0f, 0f, 1.8f, 0.65f, 0.42f), (0f, -0.45f, 1.8f, 0.3f, 0.85f)));
Check("people on a sofa sit side by side with their backs to the backrest", sofa.Count >= 2 && sofa.Take(2).All(seat => seat is { Backed: true, Yaw: 0f }));
Check("nobody sits with their legs in a wall", Furniture.Seats(Room(
    (0f, 0f, 0.5f, 0.5f, 0.45f), (0f, 0f, 1.4f, 1.4f, 0f),
    (0f, 0.6f, 3f, 0.5f, 2f), (0f, -0.6f, 3f, 0.5f, 2f), (0.6f, 0f, 0.5f, 3f, 2f), (-0.6f, 0f, 0.5f, 3f, 2f))).Count == 0);
var kitchen = Room((0f, 0f, 1.2f, 0.8f, 0.75f), (0f, -0.95f, 0.5f, 0.5f, 0.45f));
Check("a chair at a table faces it", Furniture.Seats(kitchen).Any(seat => seat is { AtTable: true, Yaw: 0f }));
Check("a table is no seat and a chair is no table", Furniture.Tables(kitchen) is [{ Height: 0.75f }] && Furniture.Seats(kitchen).All(seat => seat.Height < 0.5f));

var hip = new Vector3(0.1f, 0.9f, -0.2f);
var (knee, foot) = TwoBoneIk.Solve(hip, 0.45f, 0.42f, new(0.2f, 0.3f, 0.2f), new(0f, 0.6f, 1f));
Check("a leg reaches the floor without changing its length", Vector3.Distance(foot, new(0.2f, 0.3f, 0.2f)) < 1e-3f &&
    MathF.Abs(Vector3.Distance(hip, knee) - 0.45f) < 1e-3f && MathF.Abs(Vector3.Distance(knee, foot) - 0.42f) < 1e-3f && knee.Z > 0f);
var far = TwoBoneIk.Solve(hip, 0.45f, 0.42f, hip + new Vector3(0f, -3f, 0f), hip + Vector3.UnitZ);
Check("a leg out of reach is not stretched", MathF.Abs(Vector3.Distance(hip, far.Tip) - 0.87f) < 1e-3f);

var place = new Vector3(1.5f, -2f, 300.25f);
Message[] messages = {
    new Hello(7), new Welcome(), new Answered(3, "player", ""), new ItemDropped("item", new byte[] { 1, 2, 3 }, place, 90f), new ItemRemoved("item"),
    new BodyLaid("body", new byte[70000], place, 12f, "Floor_1"), new CasingsScattered("ammo", 12, place, 0.8f, 99),
    new Painted(new Mark(MarkKind.Bullets, place, Vector3.UnitZ, 4, 0.2f, 5)), new Bloodied("bot"), new Posed("bot", "Back_Wall", 45f, null, 0f),
    new Posed("bot", "BTR_Loop", 45f, place, 0.5f), new HeadTurned("bot", -30f), new StoodUp("bot"), new Behaved("bot", true, false),
    new LightOn(1, place, Vector3.One, 7f, 1.5f), new LightOff(1), new PromptOn(2, place, "Cut loose", Need.Knife), new PromptOff(2), new SafeOpened("safe"),
};
bool Same(Message sent, Message read) => (sent, read) switch {
    (ItemDropped a, ItemDropped b) => a.Item.SequenceEqual(b.Item) && a with { Item = b.Item } == b,
    (BodyLaid a, BodyLaid b) => a.Profile.SequenceEqual(b.Profile) && a with { Profile = b.Profile } == b,
    _ => sent == read,
};
Check("every message arrives as it was sent", messages.Select(message => message.GetType()).Distinct().Count() ==
    typeof(Message).Assembly.GetTypes().Count(type => type.IsSubclassOf(typeof(Message)) && !type.IsAbstract) &&
    messages.All(message => Wire.Read(Wire.Write(42, message)) is (42, var read) && Same(message, read)));

bool Refused(byte[] bytes) {
    try { Wire.Read(bytes); return false; }
    catch (InvalidDataException) { return true; }
}
var whole = Wire.Write(1, messages[3]);
Check("a cut off message is refused", Enumerable.Range(0, whole.Length).All(length => Refused(whole[..length])));
var foreign = Wire.Write(1, new Welcome());
foreign[0]++;
Check("a message of another version is refused", Refused(foreign) && Wire.VersionOf(foreign) != Wire.Version);

var journal = new Journal();
foreach (var message in messages) if (message is Cue cue) journal.Add(cue);
var lootLeft = true;
journal.Add(() => lootLeft ? new ItemRemoved("stands for a drop") : null);
journal.Add(new PromptOn(8, place, "Give medkit", Need.Medkit));
Check("a late guest is not told what is already over", journal.Entries.All(entry => entry() is not (Posed or HeadTurned or LightOn or PromptOn { Id: 2 })) &&
    journal.Entries.Any(entry => entry() is PromptOn { Id: 8 }) && journal.Entries.Any(entry => entry() is BodyLaid));
lootLeft = false;
Check("a late guest is not told of things that are gone", journal.Entries.Count(entry => entry() == null) == 1);
return failed;
