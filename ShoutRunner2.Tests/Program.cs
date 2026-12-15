using ShoutRunner;
using ShoutRunner.Runtime;
using System.Numerics;

static void Check(bool value, string message)
{
    if (!value) throw new Exception(message);
}

if (args is ["--write-fresh", var outputPath])
{
    File.WriteAllText(outputPath, Config.CreateFresh().ToJson());
    return;
}

var officialWorlds = WorldCatalog.All();
Check(officialWorlds.Count == 85 && officialWorlds.Select(w => w.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 85,
    "The bundled public World catalog must contain every unique Lodestone World");
var regionCounts = officialWorlds.GroupBy(w => WorldCatalog.RegionLabel(w.Region))
    .ToDictionary(g => g.Key, g => g.Count());
Check(regionCounts["North America"] == 32 && regionCounts["Europe"] == 16
    && regionCounts["Japan"] == 32 && regionCounts["Oceania"] == 5,
    "All four physical regions must be populated");
Check(WorldCatalog.WorldsInRegion("Oceania").Any(w => w.Name == "Sophia" && w.DataCenter == "Materia"),
    "Oceania destination Worlds must be available without a loaded game sheet");
var dcCounts = officialWorlds.GroupBy(w => w.DataCenter).ToDictionary(group => group.Key, group => group.Count());
Check(dcCounts.Count == 11 && dcCounts.All(group => group.Value == (group.Key == "Materia" ? 5 : 8)),
    "Every logical DC must contain the expected unique Worlds");

var fresh = Config.CreateFresh();
Check(!fresh.HasSelection && fresh.Active.Nodes.Count == 0 && fresh.FindPreset("") == null,
    "No preset may be selected on startup");
fresh.ActivePresetId = fresh.Presets.Single().Id;
var defaultJobs = RoutePlanner.Build(fresh.Active, officialWorlds);
Check(fresh.Version == Config.CurrentVersion && fresh.Presets.Count == 1
    && fresh.Active.Nodes.Count == 1 && fresh.Active.Nodes[0].Children.Count == 1,
    "Fresh data must contain one Default route tree");
Check(defaultJobs.Count == 16
    && defaultJobs.Select(job => job.World).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 16
    && defaultJobs.All(job => job.Region == "Europe" && job.Actions.Count == 1
        && job.Actions[0].Node.Kind == NodeKind.Cmd
        && job.Actions[0].Node.Rows.Count == 1
        && job.Actions[0].Node.Rows[0].Text == "/echo Hallo"),
    "The Default preset must visit all EU worlds and run exactly one echo command per world");
fresh.Active.Nodes.Add(fresh.Active.Nodes[0]);
var cleanedDuplicate = Config.FromJson(fresh.ToJson());
Check(!cleanedDuplicate.HasSelection, "Reload must clear the session selection");
cleanedDuplicate.ActivePresetId = cleanedDuplicate.Presets.Single().Id;
Check(cleanedDuplicate.Active.Nodes.Count == 1 && RoutePlanner.Build(cleanedDuplicate.Active, officialWorlds).Count == 16,
    "Repeated node IDs in saved data must not duplicate the route tree");

var catalog = new List<WorldEntry>
{
    new("Beta", "Light", 3), new("Alpha", "Light", 3),
    new("Delta", "Chaos", 3), new("Gamma", "Chaos", 3),
    new("Sophia", "Materia", 4),
};
var preset = new RoutePreset { Name = "test" };
var phys = new RouteNode { Kind = NodeKind.Phys, Choices = new() { "Europe" } };
var log = new RouteNode { Kind = NodeKind.Log, All = true };
var world = new RouteNode { Kind = NodeKind.World, All = true };
var city = new RouteNode { Kind = NodeKind.City, Choices = new() { "Kugane", "Gridania" } };
city.Children.Add(new RouteNode { Kind = NodeKind.Speak, Rows = new() { new TextRow { Text = "Hello" } } });
world.Children.Add(city); log.Children.Add(world); phys.Children.Add(log); preset.Nodes.Add(phys);

var jobs = RoutePlanner.Build(preset, catalog);
Check(jobs.Select(j => j.World).SequenceEqual(new[] { "Delta", "Gamma", "Alpha", "Beta" }),
    "DC and world expansion must be alphabetical");
Check(jobs.All(j => j.Actions.Select(a => a.Target).Where(x => x.Length > 0)
    .SequenceEqual(new[] { "Kugane", "Gridania" })), "City expansion must preserve the selected order");
Check(jobs.All(j => j.Actions.Count == 4), "City child actions must repeat for each city");

var copy = preset.Copy("copy");
Check(copy.Id != preset.Id && copy.Nodes[0].Id != phys.Id
    && copy.Nodes[0].Children[0].Id != log.Id, "Duplication must create new IDs throughout the subtree");

var progress = jobs.ToDictionary(j => j.World, j => new WorldProgress { World = j.World });
progress["Delta"].Result = WorldResult.Deferred;
var next = RouteScheduler.ChooseNext(jobs, j => progress[j.World], _ => true, "", "Chaos");
Check(next?.World == "Gamma", "Finish other pending worlds in the deferred DC first");
progress["Gamma"].Result = WorldResult.Deferred;
next = RouteScheduler.ChooseNext(jobs, j => progress[j.World], _ => true, "", "Chaos");
Check(next?.World == "Alpha", "Switch to another DC before retrying deferred worlds");
progress["Alpha"].Result = WorldResult.Complete;
progress["Beta"].Result = WorldResult.Complete;
next = RouteScheduler.ChooseNext(jobs, j => progress[j.World], j =>
    progress[j.World].Result is not (WorldResult.Complete or WorldResult.Inaccessible), "", "Chaos");
Check(next?.World == "Delta", "Retry deferred worlds after other work is complete");

var oceania = new RouteNode { Kind = NodeKind.Phys, Choices = new() { "Oceania" } };
var oceLog = new RouteNode { Kind = NodeKind.Log, All = true };
oceLog.Children.Add(new RouteNode { Kind = NodeKind.World, All = true });
oceania.Children.Add(oceLog); preset.Nodes.Add(oceania);
var staged = RoutePlanner.Build(preset, catalog);
var status = staged.ToDictionary(j => j.World, j => new WorldProgress { World = j.World });
var stageNext = RouteScheduler.ChooseNext(staged, j => status[j.World], _ => true, "", "");
Check(stageNext?.Region == "Europe", "First physical node must run first");
foreach (var job in staged.Where(j => j.Region == "Europe")) status[job.World].Result = WorldResult.Inaccessible;
stageNext = RouteScheduler.ChooseNext(staged.Where(j => status[j.World].Result is not (WorldResult.Complete or WorldResult.Inaccessible)),
    j => status[j.World], _ => true, "", "");
Check(stageNext?.World == "Sophia", "Next physical node starts after first is finished");
status["Delta"].Result = WorldResult.Deferred;
stageNext = RouteScheduler.ChooseNext(staged.Where(j => j.World is "Delta" or "Sophia"),
    j => status[j.World], j => j.World != "Delta", "", "Chaos");
Check(stageNext == null, "A deferred physical stage must not be skipped while waiting");
status["Delta"].Result = WorldResult.Traveling;
status["Gamma"].Result = WorldResult.Pending;
stageNext = RouteScheduler.ChooseNext(staged.Where(j => j.Stage == 0),
    j => status[j.World], _ => true, "Light", "");
Check(stageNext?.World == "Delta", "Resume an in-flight world travel before new pending worlds");

var gotoNode = new RouteNode { Kind = NodeKind.Goto, Position = new Vector3(12.5f, 3, -42.75f), MapId = 144, IgnoreMapCheck = true };
city.Children.Add(gotoNode);
var persisted = new Config { Presets = new() { preset }, ActivePresetId = preset.Id };
persisted.Progress.Add(new WorldProgress { PresetId = preset.Id, NodeId = world.Id,
    World = "Delta", Result = WorldResult.Deferred, FirstAttemptUtc = DateTime.UtcNow, PendingTravel = "World" });
var restored = Config.FromJson(persisted.ToJson());
var restoredGoto = restored.Presets[0].Nodes[0].Children[0].Children[0].Children[0].Children[1];
Check(restoredGoto.Kind == NodeKind.Goto && restoredGoto.MapId == 144
    && restoredGoto.Position == gotoNode.Position && restoredGoto.IgnoreMapCheck,
    "Node hierarchy and coordinates must survive config serialization");
Check(restored.Progress[0].Result == WorldResult.Deferred && restored.Progress[0].PendingTravel == "World",
    "Travel checkpoint must survive config serialization");

city.Choices.Add("gridania");
Check(RoutePlanner.Build(preset, catalog).Where(job => job.Region == "Europe")
    .All(job => job.Actions.Count(action => action.Node.Kind == NodeKind.City) == 2),
    "A city selected twice must only be visited once per World and City node");
var normalized = Config.FromJson(persisted.ToJson());
var normalizedCity = normalized.Presets[0].Nodes[0].Children[0].Children[0].Children[0];
Check(normalizedCity.Choices.Count == 2, "Duplicate stored city choices must be removed on load");

Console.WriteLine("Route planning and DC deferral checks passed.");

var oldConfig = Config.FromJson("""{"Presets":[{"Name":"Existing"}]}""");
static bool HasDefaultFinish(Config config) => config.FinishNodes is
    [{ Kind: NodeKind.Pause, DelaySeconds: 5, Enabled: true }, { Kind: NodeKind.Home, Shortcut: "", Enabled: true }];
Check(HasDefaultFinish(fresh) && HasDefaultFinish(oldConfig) && HasDefaultFinish(cleanedDuplicate) && oldConfig.EchoPlainCommands,
    "The global default is a five-second pause followed by home world, exactly once");
oldConfig.FinishNodes.Clear();
Check(Config.FromJson(oldConfig.ToJson()).FinishNodes.Count == 0, "An intentionally empty Finish must stay empty");
Check(fresh.FormatCommand("  Test  ") == "/echo Test" && fresh.FormatCommand(" /li ") == "/li"
    && fresh.FormatCommand("   ") == "", "Only plain commands need an echo prefix");
persisted.EchoPlainCommands = false;
persisted.FinishNodes =
[
    new() { Kind = NodeKind.Home },
    new() { Kind = NodeKind.MultiMode },
    new() { Kind = NodeKind.Relog, CharacterId = 42, Character = "New Player@Alpha" },
    new() { Kind = NodeKind.Home },
    new() { Kind = NodeKind.Pause, DelaySeconds = 10 },
    new() { Kind = NodeKind.AutoMode },
    new() { Kind = NodeKind.Cmd, Rows = [new TextRow { Text = "/li" }] },
    new() { Kind = NodeKind.Restart },
];
var roundTrip = Config.FromJson(persisted.ToJson());
roundTrip.ActivePresetId = preset.Id;
Check(roundTrip.FormatCommand("Test") == "Test" && roundTrip.FinishNodes[2].CharacterId == 42
    && roundTrip.FinishNodes[6].Rows.Single().Text == "/li", "Routine and protection override must persist");
var duplicate = roundTrip.Active.Copy("second");
roundTrip.Presets.Add(duplicate);
roundTrip.ActivePresetId = duplicate.Id;
roundTrip.Presets.RemoveAll(p => p.Id != duplicate.Id);
Check(roundTrip.FinishNodes[2].CharacterId == 42 && Config.FromJson(roundTrip.ToJson()).FinishNodes.Count == 8,
    "Duplicating, switching and deleting presets must leave Finish unchanged");
Check(EndRoutine.Validate(RoutePlanner.BuildFinish(persisted.FinishNodes)) == null, "Example routine should be valid");
static RouteAction Step(NodeKind kind, ulong cid = 0) => new(new RouteNode { Kind = kind, CharacterId = cid });
Check(EndRoutine.Validate([Step(NodeKind.Restart), Step(NodeKind.Home)]) != null
    && EndRoutine.Validate([Step(NodeKind.Relog)]) != null
    && EndRoutine.Validate([Step(NodeKind.Cmd)]) != null
    && EndRoutine.Validate([Step(NodeKind.Logout), Step(NodeKind.Home)]) != null,
    "Reject incomplete steps and unreachable actions");

var session = new FakeSession();
var routine = new EndRoutine(RoutePlanner.BuildFinish(roundTrip.FinishNodes));
var start = DateTime.UtcNow;
void TickAt(int seconds, EndResult expected)
{
    var actual = routine.Tick(start.AddSeconds(seconds), session);
    Check(actual == expected, $"End step {routine.Index} at {seconds}s returned {actual}, expected {expected}");
    if (actual is EndResult.Next or EndResult.RunAction) routine.Advance();
}
TickAt(0, EndResult.RunAction);
TickAt(1, EndResult.Waiting);
TickAt(2, EndResult.Waiting);
session.MultiEnabled = true;
TickAt(3, EndResult.Next);
TickAt(4, EndResult.Waiting);
TickAt(5, EndResult.Waiting);
session.Ready = false;
session.CharacterId = 42;
TickAt(6, EndResult.Waiting);
session.Ready = true;
TickAt(7, EndResult.Waiting);
session.CharacterId = 43;
TickAt(9, EndResult.Waiting);
session.CharacterId = 42;
TickAt(10, EndResult.Waiting);
TickAt(12, EndResult.Next);
TickAt(13, EndResult.RunAction);
TickAt(14, EndResult.Waiting);
routine.Resume(TimeSpan.FromSeconds(5));
TickAt(28, EndResult.Waiting);
TickAt(29, EndResult.Next);
TickAt(30, EndResult.Next);
TickAt(31, EndResult.RunAction);
TickAt(32, EndResult.Restart);
Check(session.Calls.SequenceEqual(["multi", "relog 42", "auto"]), "Dispatch each action exactly once");

routine = new EndRoutine([Step(NodeKind.Logout), Step(NodeKind.Relog, 7)]);
TickAt(0, EndResult.Waiting);
session.Ready = false;
TickAt(1, EndResult.Waiting);
session.AtTitle = true;
session.CharacterId = 7; // A cached ID at the title screen is not a login.
TickAt(2, EndResult.Next);
TickAt(3, EndResult.Waiting);
Check(session.Calls.TakeLast(2).SequenceEqual(["logout", "relog 7"]), "Wait for title before relog");
try
{
    TickAt(950, EndResult.Waiting);
    throw new Exception("A failed character switch must time out");
}
catch (TimeoutException) { }
routine = new EndRoutine([]);
TickAt(0, EndResult.Finished);
Console.WriteLine("End routine and command protection checks passed.");

var migrated = Config.FromJson("""
    {"Presets":[{"Id":"810882d5-464f-448e-88fa-f61125ab6d32","EndSteps":[
    {"Kind":0,"Command":"Test"},{"Kind":3,"CharacterId":27,"Character":"A@B"},{"Kind":7,"Seconds":12}]}],
    "ActivePresetId":"810882d5-464f-448e-88fa-f61125ab6d32"}
    """);
Check(!migrated.HasSelection && HasDefaultFinish(migrated) && !migrated.ToJson().Contains("EndSteps"),
    "Old preset commands must never become global");
var previous = Config.FromJson("""{"Presets":[{"FinishNodes":[{"Kind":9}]}]}""");
Check(HasDefaultFinish(previous) && previous.ToJson().Split("FinishNodes").Length == 2,
    "Legacy logout must not become global and Finish should only be serialized at the root");

var first = new RoutePreset { Name = "Ein einfaches Preset" };
var second = first.Copy(first.Name);
var names = new Config { Presets = [first, second], ActivePresetId = second.Id };
Check(names.FindPreset("  EIN einfaches Preset ") == first && names.FindPreset("") == second
    && names.FindPreset("Ein") == null && first.Id != second.Id, "Look up full names in list order or use the selected ID");
var tree = new Config
{
    FinishNodes = [new() { Kind = NodeKind.Home, Shortcut = "inn" }, phys.Copy(),
        new() { Kind = NodeKind.Restart, Enabled = false }, new() { Kind = NodeKind.Home, Shortcut = "gc" }]
};
var planned = RoutePlanner.BuildFinish(tree.FinishNodes, catalog);
Check(planned.First().Node.Shortcut == "inn" && planned.Last().Node.Shortcut == "gc"
    && planned.Where(a => a.Node.Kind == NodeKind.World).Select(a => a.Target).SequenceEqual(["Delta","Gamma","Alpha","Beta"])
    && planned.Count(a => a.Node.Kind == NodeKind.City) == 8 && planned.All(a => a.Node.Kind != NodeKind.Restart)
    && RoutePlanner.Build(tree.Active, catalog).Count == 0, "Finish trees must expand independently in order");
var treeCopy = Config.FromJson(tree.ToJson());
Check(treeCopy.FinishNodes[0].Shortcut == "inn" && treeCopy.FinishNodes[1].Children[0].Id == tree.FinishNodes[1].Children[0].Id,
    "Persist a shared finish tree without any presets");
Console.WriteLine("Preset lookup, migration and global Finish checks passed.");

#if DEBUG
var testWorld = RoutePlanner.BuildNodeTest(world, preset, "Europe", ["Light"], catalog).Actions.Single();
var testCity = RoutePlanner.BuildNodeTest(city, preset, "Europe", ["Light"], catalog).Actions.Single();
Check(testWorld.Target == "Alpha" && testCity.Target == "Kugane"
    && testWorld.Node.Children.Count == 0 && testCity.Node.Children.Count == 0
    && world.Children.Count > 0 && city.Children.Count > 0, "Test only the first eligible destination without children");
Check(RoutePlanner.BuildNodeTest(phys, preset, "", null, catalog).Actions.Count == 0
    && RoutePlanner.BuildNodeTest(log, preset, "Europe", null, catalog).Actions.Count == 0,
    "Region and DC filters cannot trigger child actions");
var command = new RouteNode { Kind = NodeKind.Cmd, Enabled = false, Rows = [new() { Text = "Test" }],
    Children = [new() { Kind = NodeKind.Logout }] };
var testCommand = RoutePlanner.BuildNodeTest(command, new RoutePreset(), "", null).Actions.Single().Node;
Check(testCommand.Enabled && testCommand.Rows.Single().Text == "Test" && !command.Enabled && testCommand.Children.Count == 0,
    "Single-node test uses a detached copy without changing the configured node");
var restartTest = RoutePlanner.BuildNodeTest(new() { Kind = NodeKind.Restart }, preset, "", null, catalog).Actions;
Check(restartTest.Count(a => a.Node.Kind == NodeKind.World) == RoutePlanner.Build(preset, catalog).Count
    && restartTest.All(a => a.Node.Kind != NodeKind.Restart), "Restart test runs one pass without looping");
Console.WriteLine("Debug node isolation checks passed.");
#endif

sealed class FakeSession : IEndSession
{
    public List<string> Calls { get; } = [];
    public bool Ready { get; set; } = true;
    public bool AtTitle { get; set; }
    public ulong CharacterId { get; set; } = 1;
    public bool MultiEnabled { get; set; }
    public void Logout() => Calls.Add("logout");
    public void EnableAuto() => Calls.Add("auto");
    public void EnableMulti() => Calls.Add("multi");
    public void Relog(ulong id) => Calls.Add($"relog {id}");
}
