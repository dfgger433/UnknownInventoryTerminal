// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NotEnoughItems;
using UnityEngine;

namespace UnknownInventoryTerminal.Tests
{
    [TestClass]
    [DoNotParallelize]
    public sealed class NeiBridgeTests
    {
        private const string Guid = "casualtiesunknown.notenoughitems";
        private readonly ManualLogSource _log = new();

        [TestCleanup]
        public void ClearProvider()
        {
            Chainloader.PluginInfos.Remove(Guid);
            Assert.IsFalse(NeiBridge.IsAvailable(_log));
        }

        [TestMethod]
        public void NewProviderExposesOnlyResolvedPatternsAndDispatchesTypedIds()
        {
            Assert.IsFalse(NeiBridge.IsAvailable(_log));
            Assert.IsNull(NeiBridge.TryQueryCraftables(_log, "", false));
            var window = new NeiWindow();
            var provider = new Provider(window);
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;

            Assert.IsTrue(NeiBridge.IsAvailable(_log));
            Assert.IsNull(window.Library);
            var entries = NeiBridge.TryQueryCraftables(_log, "", descending: true)!;
            var library = window.Library;
            Assert.IsNotNull(library, "Saved patterns should load even before the first NEI order.");
            CollectionAssert.AreEqual(new[] { "liquid:part", "item:part" }, entries.Select(e => e.BrowseId).ToArray());
            Assert.IsTrue(entries[0].IsLiquid);
            Assert.AreEqual("Mix", entries[0].RecipeName);
            Assert.AreEqual("合成", entries[0].BadgeText);
            Assert.AreEqual((window.Art.Icon, window.Art.IconColor), entries[0].Icon);
            Assert.HasCount(0, NeiBridge.TryQueryCraftables(_log, "unmatched", false)!);
            Assert.AreSame(library, window.Library, "Do not reload the library for each query.");

            Assert.IsFalse(NeiBridge.IsModalOpen(_log));
            Assert.IsNotNull(NeiBridge.TryOpenOrder(_log, entries[0].BrowseId, provider.ReturnToBackpack));
            Assert.IsTrue(NeiBridge.IsModalOpen(_log));
            CollectionAssert.AreEqual(new[] { "backpack", "refresh", "mode:library", "amount:library:liquid:part" }, window.Events);
            Assert.IsNull(window.LookedUp);
            Assert.IsTrue(NeiBridge.TryLookupRecipe(_log, entries[1].BrowseId));
            Assert.AreEqual(("item:part", false), window.LookedUp);
        }

        [TestMethod]
        public void OnlyAvailablePatternsCanHandOffAndNoPanelFallbackIsAllowed()
        {
            var window = new NeiWindow();
            var provider = new Provider(window);
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;
            var id = NeiBridge.TryQueryCraftables(_log, "", false)![0].BrowseId;
            bool Open(string product) => NeiBridge.TryOpenOrder(_log, product, provider.ReturnToBackpack) != null;

            Assert.IsFalse(Open(""));
            Assert.IsFalse(Open("item:gone"));
            provider.DebugRequireCraftingPanel = true;
            Assert.IsFalse(Open(id));
            provider.DebugRequireCraftingPanel = false;
            provider.OverlayActive = false;
            Assert.IsFalse(Open(id));
            provider.OverlayActive = true;
            window.AcceptsMiddleOrder = false;
            Assert.IsFalse(Open(id));
            window.AcceptsMiddleOrder = true;
            Assert.IsNull(NeiBridge.TryOpenOrder(_log, id, () => false));
            Assert.IsEmpty(window.Events);
            Assert.IsNull(window.LookedUp);
        }

        [TestMethod]
        public void HostMustActuallySwitchAndPatternMustSurviveModeReload()
        {
            var window = new NeiWindow();
            var provider = new Provider(window);
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;
            var id = NeiBridge.TryQueryCraftables(_log, "", false)![0].BrowseId;

            Assert.IsNull(NeiBridge.TryOpenOrder(_log, id, () => true), "NEI still sees the terminal.");
            CollectionAssert.AreEqual(new[] { "refresh" }, window.Events);
            window.Events.Clear();
            window.RemovePatternOnReload = true;
            Assert.IsNull(NeiBridge.TryOpenOrder(_log, id, provider.ReturnToBackpack));
            CollectionAssert.AreEqual(new[] { "backpack", "refresh", "mode:library" }, window.Events);
            Assert.IsNull(window.LookedUp, "An obsolete pattern must not enter NEI's recipe chooser.");
        }

        [TestMethod]
        [DataRow("item:part", true)]
        [DataRow("liquid:part", false)]
        public void OnlyReturnAfterBothOrderPageAndBackpackProductionFinish(string id, bool multiFrame)
        {
            var window = new NeiWindow();
            var provider = new Provider(window);
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;
            NeiBridge.TryQueryCraftables(_log, "", false);
            var order = NeiBridge.TryOpenOrder(_log, id, provider.ReturnToBackpack);
            Assert.IsNotNull(order);
            Assert.AreEqual(NeiBridge.OrderState.Waiting, order.Poll(_log));

            window.Confirm();
            Assert.IsFalse(NeiBridge.IsModalOpen(_log), "The page is already closed during crafting.");
            if (multiFrame)
            {
                Assert.AreEqual(NeiBridge.OrderState.Waiting, order.Poll(_log));
                Assert.AreEqual(NeiBridge.OrderState.Waiting, order.Poll(_log));
            }
            window.Finish();
            Assert.AreEqual(NeiBridge.OrderState.Finished, order.Poll(_log));
            CollectionAssert.AreEqual(new[] { "backpack", "refresh", "mode:library", "amount:library:" + id }, window.Events);
        }

        [TestMethod]
        [DataRow("library")]
        [DataRow("otherProduct")]
        [DataRow("disabled")]
        [DataRow("otherProvider")]
        [DataRow("otherWindow")]
        [DataRow("otherHost")]
        [DataRow("otherModal")]
        public void AbandonReturnWhenTheDraftOrBackpackContextIsLost(string change)
        {
            var window = new NeiWindow();
            var provider = new Provider(window);
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;
            NeiBridge.TryQueryCraftables(_log, "", false);
            var order = NeiBridge.TryOpenOrder(_log, "item:part", provider.ReturnToBackpack);
            Assert.IsNotNull(order);
            switch (change)
            {
                case "library": window.ChangeProduct(null); break;
                case "otherProduct": window.ChangeProduct("liquid:part"); break;
                case "disabled": provider.OverlayActive = false; break;
                case "otherProvider": Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)new Provider(window); break;
                case "otherWindow": provider.ReplaceWindow(); break;
                case "otherHost": provider.IsNativeInventory = false; break;
                case "otherModal": window.Confirm(); window.Finish(); window.Lookup("item:part", false); break;
            }
            Assert.AreEqual(NeiBridge.OrderState.Abandoned, order.Poll(_log));
        }

        [TestMethod]
        public void MissingLanguageSettingsDoNotDiscardResolvedPatterns()
        {
            var provider = new Provider(new NeiWindow()) { LanguageReady = false };
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;
            var entries = NeiBridge.TryQueryCraftables(_log, "", false)!;
            Assert.HasCount(2, entries);
            Assert.IsNull(entries[0].BadgeText);
            provider.LanguageReady = true;
            Assert.AreEqual("合成", NeiBridge.TryQueryCraftables(_log, "", false)![0].BadgeText);
        }

        [TestMethod]
        public void OriginalBrowseSlotCyclesAndOpensTheSelectedPatternWithEmptyStorage()
        {
            var window = new NeiWindow();
            var provider = new Provider(window);
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;
            var layout = new Ae2TerminalLayout(2560, 1440, TerminalHeight.Small);
            var input = new TerminalButtonInput();
            var mode = TerminalBrowseMode.StoredAndCraftable;
            var rows = NeiBridge.TryQueryCraftables(_log, "", false)!;
            foreach (var expected in new[] { TerminalBrowseMode.Stored, TerminalBrowseMode.Craftable, TerminalBrowseMode.StoredAndCraftable })
            {
                var hit = TerminalButtonInput.HitTest(layout, layout.Left + 17 * layout.Scale, layout.Top + 35 * layout.Scale,
                    canReturn: false, browseAvailable: NeiBridge.IsAvailable(_log));
                Assert.AreEqual(TerminalButton.Browse, hit);
                Assert.IsTrue(input.Press(hit, 0));
                Assert.AreEqual(TerminalButton.Browse, input.Release(hit, 0));
                mode = BrowseProjection.Next(mode);
                Assert.AreEqual(expected, mode);
                var visible = BrowseProjection.Craftables(mode, Array.Empty<Core.InventoryEntry>(), rows);
                Assert.HasCount(expected == TerminalBrowseMode.Stored ? 0 : 2, visible);
            }
            Assert.IsNotNull(NeiBridge.TryOpenOrder(_log, rows[0].BrowseId, provider.ReturnToBackpack));
            Assert.IsNull(NeiBridge.TryOpenOrder(_log, rows[0].BrowseId, provider.ReturnToBackpack), "Don't replace an open draft.");
            CollectionAssert.AreEqual(new[] { "backpack", "refresh", "mode:library", "amount:library:item:part" }, window.Events);
        }

        [TestMethod]
        public void SameDescriptionQuerySeesNewlyIndexedDetails()
        {
            var window = new NeiWindow();
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)new Provider(window);
            Assert.HasCount(0, NeiBridge.TryQueryCraftables(_log, "#filter", false)!);
            window.PublishExpandedDescription();
            Assert.HasCount(2, NeiBridge.TryQueryCraftables(_log, "#filter", false)!);
        }

        [TestMethod]
        public void BindsLegacyEightParameterQueryAndRejectsRequiredSuffix()
        {
            var legacy = Bind(typeof(LegacyOrderPatternQuery));
            var rows = legacy.Query(new Catalog(), new RecipePatternLibrary().Patterns, "legacy", true,
                new PinyinSearch(), id => "source " + id, readDescription: null)!.Cast<OrderPatternRow>().ToArray();
            Assert.AreEqual("legacy", rows.Single().DisplayName);
            Assert.ThrowsExactly<MissingMethodException>(() => Bind(typeof(UnsupportedOrderPatternQuery)));

            static NeiBridge.OrderRows Bind(Type query) => new(query, typeof(OrderPatternRow), typeof(Catalog),
                typeof(IReadOnlyList<RecipePattern>), typeof(CatalogItem), typeof(OrderPatternSort), typeof(PinyinSearch));
        }
    }
}

namespace UnityEngine
{
    internal sealed class Sprite;
}

// Structural doubles for the optional provider. Deliberately keep the same private reflection surface.
namespace NotEnoughItems
{
    internal sealed class Provider(NeiWindow window) : BepInEx.BaseUnityPlugin
    {
        private NeiWindow _window = window;
        internal void ReplaceWindow() => _window = new NeiWindow();
        private bool _backpack;
        internal bool OverlayActive { get; set; } = true;
        internal bool DebugRequireCraftingPanel { get; set; }
        internal bool IsNativeInventory { get; set; }
        internal bool ReturnToBackpack()
        {
            _window.Events.Add("backpack");
            return _backpack = true;
        }
        private void DetectSurface(bool refresh = false)
        {
            if (!refresh) return;
            _window.Events.Add("refresh");
            IsNativeInventory = _backpack;
        }
        internal PinyinSearch Pinyin { get; } = new();
        internal bool LanguageReady { get; set; } = true;
        internal bool Chinese => LanguageReady ? true : throw new InvalidOperationException("Language not initialized");
    }

    internal sealed class NeiWindow
    {
        private readonly Catalog _catalog = new();
        private RecipePatternLibrary? _orderPatterns = null; // Set by the bridge on first browse.
        private readonly DescriptionSearchIndex _descriptionIndex = new();
        internal CatalogItem Art => _catalog.Art;
        internal RecipePatternLibrary? Library => _orderPatterns;
        internal List<string> Events { get; } = new();
        internal bool AcceptsMiddleOrder { get; set; } = true;
        private string? _orderProduct;
        private bool _producing;
        internal bool OrderMode { get; private set; }
        internal bool ModalOpen => OrderMode || LookedUp != null;
        internal void ChangeProduct(string? id) => _orderProduct = id;
        internal void Confirm()
        {
            Assert.IsNotNull(_orderProduct);
            OrderMode = false;
            _orderProduct = null;
            _producing = true;
        }
        internal void Finish()
        {
            Assert.IsTrue(_producing);
            _producing = false;
        }
        internal bool RemovePatternOnReload { get; set; }
        internal (string, bool)? LookedUp { get; private set; }
        private void SwitchOrderMode(string source)
        {
            Events.Add("mode:" + source);
            OrderMode = !OrderMode;
            if (RemovePatternOnReload) _orderPatterns = new RecipePatternLibrary { Patterns = [] };
        }
        private void OpenOrderAmount(string browseId, string source = "catalog")
        {
            if (_orderPatterns?.Resolve(browseId, _catalog) == null) Lookup(browseId, false);
            else
            {
                _orderProduct = browseId;
                Events.Add($"amount:{source}:{browseId}");
            }
        }
        internal void Lookup(string id, bool usage, string[]? contents = null) => LookedUp = (id, usage);
        internal void PublishExpandedDescription() => _descriptionIndex.Text = "filter";
    }

    internal sealed class Catalog
    {
        internal CatalogItem Art { get; } = new();
        public bool TryGetItem(string id, out CatalogItem? item)
        {
            item = id == "liquid:part" ? Art : null;
            return item != null;
        }
    }

    internal sealed class CatalogItem
    {
        internal Sprite Icon { get; } = new();
        internal Color IconColor { get; } = new(1, 0, 0, 1);
    }

    internal sealed record Recipe(string Name);
    internal sealed record RecipePattern(string OutputId);
    internal sealed class RecipePatternLibrary
    {
        internal IReadOnlyList<RecipePattern> Patterns { get; init; } = [new("item:part"), new("liquid:part"), new("item:gone")];
        internal Recipe? Resolve(string outputId, Catalog catalog) =>
            outputId != "item:gone" && Patterns.Any(p => p.OutputId == outputId) ? new Recipe("Mix") : null;
        internal static RecipePatternLibrary OpenLocal() => new();
    }

    internal sealed record OrderPatternRow(string OutputId, string DisplayName, Recipe? Recipe)
    {
        internal bool IsLiquid => OutputId.StartsWith("liquid:", StringComparison.Ordinal);
        internal bool IsCraftable => Recipe != null;
    }

    internal enum OrderPatternSort { StoredAmount, Name, Rules }
    internal enum OrderPatternView { Management, Terminal }
    internal sealed class PinyinSearch;
    internal sealed class RuleSort;
    internal sealed class DescriptionSearchIndex
    {
        internal string Text { get; set; } = "";
        internal string Get(CatalogItem item) => Text;
    }

    internal sealed class OrderPatternQuery
    {
        private IReadOnlyList<OrderPatternRow>? _cached;
        private string? _lastQuery;

        internal void InvalidateResults() => _lastQuery = null;

        internal IReadOnlyList<OrderPatternRow> GetRows(Catalog catalog, IReadOnlyList<RecipePattern> patterns,
            IReadOnlyDictionary<string, double> stock, string query, OrderPatternSort sort = OrderPatternSort.Name,
            bool descending = false, PinyinSearch? pinyin = null, Func<string, string>? sourceName = null,
            Func<CatalogItem, string>? readDescription = null, RuleSort? ruleSort = null,
            IReadOnlyList<CatalogItem>? ruleItems = null, OrderPatternView view = OrderPatternView.Terminal)
        {
            Assert.HasCount(0, stock);
            Assert.AreEqual(OrderPatternSort.Name, sort);
            Assert.AreEqual(OrderPatternView.Terminal, view);
            Assert.IsNotNull(pinyin);
            Assert.AreEqual("Game", sourceName?.Invoke("native"));
            Assert.IsNull(ruleSort);
            Assert.IsNull(ruleItems);
            if (_lastQuery == query) return _cached!;
            var rows = patterns.Select(p => new OrderPatternRow(p.OutputId, p.OutputId,
                p.OutputId == "item:gone" ? null : new Recipe("Mix")));
            if (descending) rows = rows.Reverse();
            _lastQuery = query;
            return _cached = query == "" || (query == "#filter" && readDescription?.Invoke(catalog.Art) == "filter") ? rows.ToArray() : [];
        }
    }

    internal sealed class LegacyOrderPatternQuery
    {
        internal IReadOnlyList<OrderPatternRow> GetRows(Catalog catalog, IReadOnlyList<RecipePattern> patterns,
            IReadOnlyDictionary<string, double> stock, string query, OrderPatternSort sort, bool descending,
            PinyinSearch? pinyin, Func<string, string>? sourceName)
        {
            Assert.IsTrue(descending);
            Assert.HasCount(0, stock);
            Assert.AreEqual(OrderPatternSort.Name, sort);
            return [new("item:part", query, new("Mix"))];
        }
    }

    internal sealed class UnsupportedOrderPatternQuery
    {
        internal IReadOnlyList<OrderPatternRow> GetRows(Catalog catalog, IReadOnlyList<RecipePattern> patterns,
            IReadOnlyDictionary<string, double> stock, string query, OrderPatternSort sort, bool descending,
            PinyinSearch? pinyin, Func<string, string>? sourceName, bool required) => [];
    }

    internal static class NativeTooltip
    {
        internal static string SourceName(string id) => id == "native" ? "Game" : id;
    }

    internal static class NeiText
    {
        internal static string Get(string key, bool chinese, params object[] args) => chinese ? "合成" : "Craft";
    }
}
