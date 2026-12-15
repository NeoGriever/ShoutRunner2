using System;
using System.Collections.Generic;
using System.Linq;

namespace ShoutRunner.Runtime;

public sealed record RouteAction(RouteNode Node, string Target = "");
public sealed record WorldJob(Guid NodeId, int Stage, string Region, string DataCenter, string World, List<RouteAction> Actions);

public static class RoutePlanner
{
    public static List<WorldJob> Build(RoutePreset preset, IReadOnlyList<WorldEntry>? catalog = null)
        => BuildWorlds(preset.Nodes, catalog);

    public static List<RouteAction> BuildFinish(IReadOnlyList<RouteNode> nodes, IReadOnlyList<WorldEntry>? catalog = null)
    {
        var result = new List<RouteAction>();
        foreach (var node in nodes.Where(n => n.Enabled))
        {
            if (node.Kind == NodeKind.Phys)
            {
                foreach (var job in BuildWorlds([node], catalog))
                {
                    result.Add(new RouteAction(new RouteNode { Kind = NodeKind.World }, job.World));
                    result.AddRange(job.Actions);
                }
            }
            else AppendAction(result, node);
        }
        return result;
    }

#if DEBUG
    public static (List<RouteAction> Actions, string Message) BuildNodeTest(RouteNode source, RoutePreset selected,
        string region, IReadOnlyList<string>? dcs, IReadOnlyList<WorldEntry>? catalog = null)
    {
        var node = source.Copy(includeChildren: false);
        node.Enabled = true;
        if (node.Kind == NodeKind.Restart)
        {
            // Run one fresh pass without resetting saved progress or entering Finish again.
            var actions = BuildFinish(selected.Nodes, catalog);
            return (actions, actions.Count == 0 ? "Select a route with world jobs to test Restart." : "Test: one route pass");
        }
        if (node.Kind is NodeKind.Phys or NodeKind.Log or NodeKind.World)
        {
            if (node.Kind == NodeKind.Phys) region = node.Choices.FirstOrDefault() ?? "";
            var worlds = (catalog ?? WorldCatalog.All())
                .Where(w => WorldCatalog.RegionLabel(w.Region) == region)
                .OrderBy(w => w.DataCenter, StringComparer.OrdinalIgnoreCase)
                .ThenBy(w => w.Name, StringComparer.OrdinalIgnoreCase);
            if (node.Kind == NodeKind.Phys)
                return ([], $"Test: {region}, {worlds.Select(w => w.DataCenter).Distinct().Count()} data centers");
            if (node.Kind == NodeKind.Log)
            {
                var count = worlds.Count(w => node.All || node.Choices.Contains(w.DataCenter, StringComparer.OrdinalIgnoreCase));
                return ([], $"Test: {region}, {count} worlds in selected data centers");
            }
            var world = worlds.FirstOrDefault(w => (dcs == null || dcs.Contains(w.DataCenter, StringComparer.OrdinalIgnoreCase))
                && (node.All || node.Choices.Contains(w.Name, StringComparer.OrdinalIgnoreCase)));
            return world == null ? ([], "Test: no eligible world.") : ([new(node, world.Name)], $"Test: {world.Name}");
        }
        if (node.Kind == NodeKind.City)
        {
            if (node.Choices.Count == 0) return ([], "Test: select a city.");
            return ([new(node, node.Choices[0])], $"Test: {node.Choices[0]}");
        }
        return ([new(node)], $"Test: {node.Kind}");
    }
#endif

    private static void AppendAction(List<RouteAction> actions, RouteNode node)
    {
        if (node.Kind != NodeKind.City)
        {
            actions.Add(new RouteAction(node));
            return;
        }
        foreach (var target in node.Choices.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            actions.Add(new RouteAction(node, target));
            foreach (var child in node.Children.Where(n => n.Enabled))
                actions.Add(new RouteAction(child));
        }
    }

    private static List<WorldJob> BuildWorlds(IEnumerable<RouteNode> nodes, IReadOnlyList<WorldEntry>? catalog)
    {
        catalog ??= WorldCatalog.All();
        var jobs = new List<WorldJob>();
        var stage = 0;
        foreach (var phys in nodes.Where(n => n.Enabled && n.Kind == NodeKind.Phys))
        {
            var region = phys.Choices.FirstOrDefault() ?? "";
            var regionWorlds = catalog.Where(w => WorldCatalog.RegionLabel(w.Region) == region).ToList();
            foreach (var log in phys.Children.Where(n => n.Enabled && n.Kind == NodeKind.Log))
            {
                var dcs = (log.All ? regionWorlds.Select(w => w.DataCenter) : log.Choices)
                    .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase);
                foreach (var dc in dcs)
                {
                    var dcWorlds = regionWorlds.Where(w => w.DataCenter.Equals(dc, StringComparison.OrdinalIgnoreCase))
                        .Select(w => w.Name).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
                    foreach (var worldNode in log.Children.Where(n => n.Enabled && n.Kind == NodeKind.World))
                    {
                        var targets = worldNode.All ? dcWorlds : worldNode.Choices.Where(w => dcWorlds.Contains(w, StringComparer.OrdinalIgnoreCase))
                            .OrderBy(w => w, StringComparer.OrdinalIgnoreCase).ToList();
                        foreach (var world in targets.Distinct(StringComparer.OrdinalIgnoreCase))
                        {
                            var actions = new List<RouteAction>();
                            foreach (var node in worldNode.Children.Where(n => n.Enabled))
                                AppendAction(actions, node);
                            jobs.Add(new WorldJob(worldNode.Id, stage, region, dc, world, actions));
                        }
                    }
                }
            }
            stage++;
        }
        return jobs;
    }
}
