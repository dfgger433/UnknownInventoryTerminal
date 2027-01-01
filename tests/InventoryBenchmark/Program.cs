// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.Globalization;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using NotEnoughItems;
using UnknownInventoryTerminal;
using UnknownInventoryTerminal.Core;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var log = new ManualLogSource();
var window = new NeiWindow();
var provider = new Provider(window);
Chainloader.PluginInfos["casualtiesunknown.notenoughitems"] = (BepInEx.BaseUnityPlugin)provider;
var search = new SearchRegistry();
using var matcher = search.RegisterMatcher((entry, term) => entry.DisplayName.StartsWith(term, StringComparison.OrdinalIgnoreCase));
Console.WriteLine($"{Environment.Version} | median of 9 batches | microseconds and managed bytes per operation");
foreach (var (count, kinds) in new[] { (2000, 2000), (5000, 5000), (10000, 10000), (5000, 100) })
{
    var source = Enumerable.Range(0, count).Select(i =>
    {
        int id = i * 7919 % kinds;
        return new InventoryEntry(i.ToString(), $"part.{id:D4}", $"物品 {id:D4}", $"bag{i % 10}", $"Pack {i % 10}",
            new object(), null, id % 8 == 0 ? "5:water" : null);
    }).ToArray();
    var current = new View();
    const TerminalBrowseMode mixed = TerminalBrowseMode.StoredAndCraftable;
    void Project(View view, TerminalBrowseMode mode = mixed, string query = "", bool quantity = false)
    {
        var outputs = mode == TerminalBrowseMode.Stored ? [] : NeiBridge.TryQueryCraftables(log, query, quantity)!;
        view.Project(source, search, query, mode, quantity, outputs);
    }
    Project(current);
    if (current.Count != kinds + 2) throw new InvalidOperationException("Lost rows or patterns");
    Console.WriteLine($"\n{count} items / {kinds} groups / {current.Active} active cells");
    Measure("open", () => Project(new View()));
    Measure("refresh", () => Project(current));
    Measure("mode cycle", () =>
    {
        Project(current, TerminalBrowseMode.Stored);
        Project(current, TerminalBrowseMode.Craftable);
        Project(current);
    });
    Measure("search 3 keys", () =>
    {
        Project(current, query: "物");
        Project(current, query: "物品 0");
        Project(current, query: "物品 0 *part.00 | missing");
    });
    Project(current);
    bool quantity = false;
    Measure("sort toggle", () => Project(current, quantity: quantity = !quantity));
    Project(current);
    int row = 0, checksum = 0;
    Measure("frame proxy", () => checksum += current.Visit(row), 500);
    Measure("scroll proxy", () => checksum += current.Visit(++row % 12), 500);
    Measure("NEI query", () => NeiBridge.TryQueryCraftables(log, "", false), 100);
    Measure("order+cancel", () =>
    {
        window.Events.Clear();
        var order = NeiBridge.TryOpenOrder(log, "item:part", provider.ReturnToBackpack)!;
        window.Cancel();
        if (order.Poll(log) != NeiBridge.OrderState.Finished) throw new InvalidOperationException();
    }, 100);
    var other = new InventoryEntry("extra", "part.0000", "物品 0000", "bag0", "Pack 0", new object());
    Measure("resume changed", () =>
    {
        (source[0], other) = (other, source[0]);
        Project(current);
    });
    GC.KeepAlive(checksum);
}

static void Measure(string name, Action action, int repetitions = 3)
{
    for (int i = 0; i < 5; i++) action();
    var time = new double[9];
    var bytes = new long[9];
    for (int batch = 0; batch < time.Length; batch++)
    {
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < repetitions; i++) action();
        time[batch] = Stopwatch.GetElapsedTime(start).TotalMicroseconds / repetitions;
        bytes[batch] = (GC.GetAllocatedBytesForCurrentThread() - allocated) / repetitions;
    }
    Array.Sort(time);
    Array.Sort(bytes);
    Console.WriteLine($"{name,-16} {time[4],10:F3} us  {bytes[4],10} B");
}

// Same synthetic entries as the baseline; include snapshot equality checks, not Unity reads.
// Enumerate one hit candidate per mounted cell; this is NOT a GPU/Unity frame time.
internal sealed class View
{
    private readonly StorageProjection _projection = new();
    private readonly StorageGrid _grid = new();
    private IReadOnlyList<InventoryEntry> _previous = [];
    internal int Count => _grid.Count;
    internal int Active => _grid.Visible(0, 3).End;
    internal void Project(InventoryEntry[] source, SearchRegistry search, string query, TerminalBrowseMode mode,
        bool quantity, IReadOnlyList<CraftableEntry> outputs)
    {
        var capture = new StorageProjection.Capture(_previous);
        foreach (var e in source)
            capture.Add(e.InstanceKey, e.TypeId, e.DisplayName, e.ContainerKey, e.ContainerName, e.NativeItem, e.Icon, e.LiquidContentsKey);
        _previous = capture.Finish();
        var rows = _projection.Rows(_previous, search, query);
        var recipes = BrowseProjection.Craftables(mode, rows, outputs);
        _grid.Build(rows, recipes, mode, quantity ? TerminalSortMode.Quantity : TerminalSortMode.Name, quantity, null, null);
    }

    internal int Visit(int row)
    {
        int total = 0;
        var view = _grid.Visible(row, 3);
        for (int i = view.Start; i < view.End; i++)
        {
            var cell = _grid[i];
            total += (cell.Entry?.InstanceKey ?? cell.Output!.BrowseId).Length;
        }
        return total;
    }
}
