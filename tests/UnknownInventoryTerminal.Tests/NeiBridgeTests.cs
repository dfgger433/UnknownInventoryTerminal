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
        public void IncompatibleProviderKeepsTheSlotUntilRemovedAndCanBeReplaced()
        {
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)new IncompatibleProvider();
            Assert.IsFalse(NeiBridge.IsAvailable(_log));
            Assert.IsTrue(NeiBridge.HasProvider);
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)new Provider(new NeiWindow());
            Assert.IsTrue(NeiBridge.IsAvailable(_log));
            Assert.IsTrue(NeiBridge.HasProvider);
            Chainloader.PluginInfos.Remove(Guid);
            Assert.IsFalse(NeiBridge.IsAvailable(_log));
            Assert.IsFalse(NeiBridge.HasProvider);
        }

        private sealed class IncompatibleProvider : BepInEx.BaseUnityPlugin;

        [TestMethod]
        public void NewProviderExposesOnlyResolvedPatternsAndDispatchesTypedIds()
        {
            Assert.IsFalse(NeiBridge.IsAvailable(_log));
            Assert.IsNull(NeiBridge.TryQueryCraftables(_log, "", false));
            var window = new NeiWindow();
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)new Provider(window);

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
            Assert.IsTrue(NeiBridge.TryOpenOrder(_log, entries[0].BrowseId));
            Assert.IsTrue(NeiBridge.IsModalOpen(_log));
            Assert.AreEqual("liquid:part", window.Ordered);
            Assert.IsTrue(NeiBridge.TryLookupRecipe(_log, entries[1].BrowseId));
            Assert.AreEqual(("item:part", false), window.LookedUp);
        }

        [TestMethod]
        public void OptionalArtworkUsesNeiPatternStatesWithoutAffectingBrowseAvailability()
        {
            Assert.IsNull(NeiBridge.TryGetPatternIcon(encoded: false));
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)new Provider(new NeiWindow());

            Assert.AreSame(NeiSkin.Blank, NeiBridge.TryGetPatternIcon(encoded: false));
            Assert.AreSame(NeiSkin.Encoded, NeiBridge.TryGetPatternIcon(encoded: true));
            try
            {
                NeiSkin.HasArtwork = false;
                Assert.IsNull(NeiBridge.TryGetPatternIcon(encoded: true));
                Assert.IsTrue(NeiBridge.IsAvailable(_log));
                Assert.HasCount(2, NeiBridge.TryQueryCraftables(_log, "", false)!);
            }
            finally { NeiSkin.HasArtwork = true; }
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
    internal sealed class Texture2D;
}

// Structural doubles for the optional provider. Deliberately keep the same private reflection surface.
namespace NotEnoughItems
{
    internal sealed class Provider(NeiWindow window) : BepInEx.BaseUnityPlugin
    {
        private readonly NeiWindow _window = window;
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
        internal bool ModalOpen => Ordered != null;
        internal string? Ordered { get; private set; }
        internal (string, bool) LookedUp { get; private set; }
        internal void OpenMiddleOrder(string product) => Ordered = product;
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
        internal IReadOnlyList<RecipePattern> Patterns { get; } = [new("item:part"), new("liquid:part"), new("item:gone")];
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

    internal static class NeiSkin
    {
        internal static readonly Texture2D Blank = new(), Encoded = new();
        internal static bool HasArtwork = true;
        private static Texture2D? CropFrame(string name) => HasArtwork ? name switch
        {
            "order_pattern" => Blank,
            "order_pattern_encoded" => Encoded,
            _ => null
        } : null;
    }
}
