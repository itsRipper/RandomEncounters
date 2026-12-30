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
return failed;
