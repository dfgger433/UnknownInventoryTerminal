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
            OrderApi.Reset();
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
            CollectionAssert.AreEqual(new[] { "backpack", "refresh", "quantity:liquid:part:1" }, window.Events);
            Assert.IsNull(window.LookedUp);
            Assert.IsTrue(NeiBridge.TryLookupRecipe(_log, entries[1].BrowseId));
            Assert.AreEqual(("item:part", false), window.LookedUp);
            Assert.IsTrue(NeiBridge.TryLookupRecipe(_log, entries[0].BrowseId, usage: true));
            Assert.AreEqual(("liquid:part", true), window.LookedUp);
        }

        [TestMethod]
        public void LegacyLookupsKeepTypedIdAndPassNoContainerContents()
        {
            var bookmark = new BookmarkLookup();
            new NeiBridge.RecipeLookup(bookmark.GetType()).Invoke(bookmark, "virtual:part", false);
            Assert.AreEqual(("virtual:part", false), bookmark.Last);
            var contents = new ContentsLookup();
            new NeiBridge.RecipeLookup(contents.GetType()).Invoke(contents, "liquid:part", true);
            Assert.AreEqual(("liquid:part", true), contents.Last);
            Assert.ThrowsExactly<MissingMethodException>(() => new NeiBridge.RecipeLookup(typeof(object)));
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
            OrderApi.IsAvailable = false;
            Assert.IsFalse(Open(id));
            OrderApi.IsAvailable = true;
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
        public void HostMustActuallySwitchBeforeSelectingQuantity()
        {
            var window = new NeiWindow();
            var provider = new Provider(window);
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;
            var id = NeiBridge.TryQueryCraftables(_log, "", false)![0].BrowseId;

            Assert.IsNull(NeiBridge.TryOpenOrder(_log, id, () => true), "NEI still sees the terminal.");
            CollectionAssert.AreEqual(new[] { "refresh" }, window.Events);
        }

        [TestMethod]
        [DataRow("missing_pattern")]
        [DataRow("unresolved_pattern")]
        [DataRow("busy")]
        [DataRow("surface_unavailable")]
        [DataRow("player_unavailable")]
        [DataRow("invalid_quantity")]
        [DataRow("manual_only")]
        [DataRow("no_producer")]
        public void RejectedRequestDoesNotRetryOrFallBackToRecipeLookup(string reason)
        {
            var window = new NeiWindow();
            var provider = new Provider(window);
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;
            OrderApi.Rejection = reason;
            var warnings = new List<string>();
            var log = new ManualLogSource { Warning = warnings.Add };
            Assert.IsNull(NeiBridge.TryOpenOrder(log, "virtual:part", provider.ReturnToBackpack));
            StringAssert.Contains(warnings.Single(), reason);
            CollectionAssert.AreEqual(new[] { "backpack", "refresh", "quantity:virtual:part:1" }, window.Events);
            Assert.IsFalse(window.ModalOpen);
            Assert.IsNull(window.LookedUp);
        }

        [TestMethod]
        public void IncompatibleApiDoesNotLeaveTerminalOrDisableBrowsingAndLookup()
        {
            var window = new NeiWindow();
            var provider = new Provider(window);
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;
            OrderApi.ApiVersion = 2;
            var warnings = new List<string>();
            var log = new ManualLogSource { Warning = warnings.Add };
            Assert.IsNull(NeiBridge.TryOpenOrder(log, "item:part", provider.ReturnToBackpack));
            StringAssert.Contains(warnings.Single(), "Unsupported NEI OrderApi version");
            Assert.IsEmpty(window.Events);
            Assert.HasCount(2, NeiBridge.TryQueryCraftables(_log, "", false)!);
            Assert.IsTrue(NeiBridge.TryLookupRecipe(_log, "item:part"));
            Assert.IsNull(NeiBridge.OrderApiV1.Bind(typeof(string).Assembly));
        }

        [TestMethod]
        public void OnlyReviewOnlyV1CanUseLegacyAmountPage()
        {
            var api = new NeiBridge.OrderApiV1(typeof(ReviewOnlyApi));
            Assert.IsTrue(api.IsAvailable());
            Assert.IsNull(api.OpenDraft);
            Assert.ThrowsExactly<MissingMethodException>(() => new NeiBridge.OrderApiV1(typeof(MalformedQuantityApi)));
        }

        [TestMethod]
        public void OlderQuantityApiStillOpensTheEditorWithoutReview()
        {
            var api = new NeiBridge.OrderApiV1(typeof(QuantityApi));
            Assert.IsNotNull(api.OpenDraft);
            Assert.IsTrue(api.OpenDraft("liquid:part", 250, out var reason));
            Assert.IsNull(reason);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void InteractiveOrderTracksTheOriginalProductWhileChoosingARecipe(bool changed)
        {
            var window = new NeiWindow();
            var provider = new Provider(window);
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;
            OrderApi.ChooseRecipe = true;
            var order = NeiBridge.TryOpenOrder(_log, "item:part", provider.ReturnToBackpack);
            Assert.IsNotNull(order);
            CollectionAssert.AreEqual(new[] { "backpack", "refresh", "choose:item:part:1" }, window.Events);
            Assert.AreEqual(NeiBridge.OrderState.Waiting, order.Poll(_log));
            if (changed)
            {
                window.ChoosePattern("liquid:part");
                Assert.AreEqual(NeiBridge.OrderState.Abandoned, order.Poll(_log));
                return;
            }
            window.SelectQuantity("item:part");
            Assert.AreEqual(NeiBridge.OrderState.Waiting, order.Poll(_log));
            window.Review(12);
            window.Confirm();
            Assert.AreEqual(NeiBridge.OrderState.Waiting, order.Poll(_log));
            window.Finish();
            Assert.AreEqual(NeiBridge.OrderState.Finished, order.Poll(_log));
        }

        [TestMethod]
        public void ExplicitCancellationReturnsWithoutWaitingForProduction()
        {
            var window = new NeiWindow();
            var provider = new Provider(window);
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;
            var order = NeiBridge.TryOpenOrder(_log, "item:part", provider.ReturnToBackpack);
            Assert.IsNotNull(order);
            window.Review(3);
            window.Cancel();
            Assert.AreEqual(NeiBridge.OrderState.Finished, order.Poll(_log));
        }

        [TestMethod]
        [DataRow("item:part", 3, true)]
        [DataRow("liquid:part", 250, false)]
        [DataRow("virtual:part", 9999, true)]
        public void OnlyReturnAfterBothOrderPageAndBackpackProductionFinish(string id, int amount, bool multiFrame)
        {
            var window = new NeiWindow();
            var provider = new Provider(window);
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;
            NeiBridge.TryQueryCraftables(_log, "", false);
            var order = NeiBridge.TryOpenOrder(_log, id, provider.ReturnToBackpack);
            Assert.IsNotNull(order);
            Assert.AreEqual(NeiBridge.OrderState.Waiting, order.Poll(_log));
            window.Review(amount);
            Assert.AreEqual(NeiBridge.OrderState.Waiting, order.Poll(_log));
            window.BackToQuantity();
            Assert.AreEqual(NeiBridge.OrderState.Waiting, order.Poll(_log));
            window.Review(amount);

            window.Confirm();
            Assert.IsFalse(NeiBridge.IsModalOpen(_log), "The page is already closed during crafting.");
            if (multiFrame)
            {
                Assert.AreEqual(NeiBridge.OrderState.Waiting, order.Poll(_log));
                Assert.AreEqual(NeiBridge.OrderState.Waiting, order.Poll(_log));
            }
            window.Finish();
            Assert.AreEqual(NeiBridge.OrderState.Finished, order.Poll(_log));
            CollectionAssert.AreEqual(new[] { "backpack", "refresh", $"quantity:{id}:1", $"start:{id}:{amount}" }, window.Events);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void BackOrRestoredLibraryReturnsToTheInventoryWithoutASecondClose(bool produced)
        {
            var window = new NeiWindow();
            var provider = new Provider(window);
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;
            var order = NeiBridge.TryOpenOrder(_log, "item:part", provider.ReturnToBackpack);
            Assert.IsNotNull(order);
            if (produced)
            {
                window.Review(4);
                window.Confirm();
                Assert.AreEqual(NeiBridge.OrderState.Waiting, order.Poll(_log));
                window.Finish();
            }
            window.ShowLibrary();
            Assert.AreEqual(NeiBridge.OrderState.Finished, order.Poll(_log));
            Assert.IsTrue(window.OrderMode, "Host refresh, not another toggle, should clear NEI's library.");
        }

        [TestMethod]
        public void LeavingTheRecipeChooserIgnoresThePreviousAwaitingIdAtLibraryRepaint()
        {
            var window = new NeiWindow();
            var provider = new Provider(window);
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;
            OrderApi.ChooseRecipe = true;
            var order = NeiBridge.TryOpenOrder(_log, "item:part", provider.ReturnToBackpack);
            Assert.IsNotNull(order);
            Assert.AreEqual(NeiBridge.OrderState.Waiting, order.Poll(_log));
            window.ShowLibrary();
            Assert.AreEqual(NeiBridge.OrderState.Finished, order.Poll(_log));
        }

        [TestMethod]
        public void DirectOrdersOwnTheHostAndOnlyTerminalHostedBackIsForwarded()
        {
            var window = new NeiWindow();
            var provider = new Provider(window);
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;
            Assert.IsFalse(NeiBridge.ReadInput(_log).BlocksToggle);
            window.ShowLibrary();
            var state = NeiBridge.ReadInput(_log);
            Assert.IsTrue(state.Order && state.BlocksClick && state.BlocksToggle);
            Assert.IsTrue(NeiBridge.IsOrderActive(_log));
            Assert.IsNull(NeiBridge.TryOpenOrder(_log, "item:part", provider.ReturnToBackpack));
            Assert.IsEmpty(window.Events);
            provider.IsNativeInventory = true;
            NeiBridge.BackFromOrder(_log);
            Assert.IsTrue(window.OrderMode);
            provider.IsNativeInventory = false;
            provider.OwnsKeyboard = true;
            NeiBridge.BackFromOrder(_log);
            Assert.IsTrue(window.OrderMode);
            provider.OwnsKeyboard = false;
            NeiBridge.BackFromOrder(_log);
            Assert.IsFalse(window.OrderMode);
            Assert.IsFalse(NeiBridge.IsOrderActive(_log));
            NeiBridge.BackFromOrder(_log);
            CollectionAssert.AreEqual(new[] { "back" }, window.Events);
        }

        [TestMethod]
        public void PointerCaptureLookupAndProductionDoNotImpersonateAnOrderPage()
        {
            var window = new NeiWindow();
            var provider = new Provider(window) { OwnsPointer = true };
            Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)provider;
            Assert.IsTrue(NeiBridge.ReadInput(_log).BlocksClick);
            Assert.IsFalse(NeiBridge.ReadInput(_log).BlocksToggle);
            provider.OwnsPointer = false;
            provider.OwnsKeyboard = true;
            Assert.IsTrue(NeiBridge.ReadInput(_log).BlocksToggle);
            provider.OwnsKeyboard = false;
            window.SelectQuantity("item:part");
            window.Review(2);
            window.Confirm();
            Assert.IsTrue(NeiBridge.ReadInput(_log) is { Order: false, BlocksToggle: true, BlocksClick: true });
            window.Finish();
            Assert.IsFalse(NeiBridge.ReadInput(_log).BlocksClick);
            Assert.IsTrue(NeiBridge.TryLookupRecipe(_log, "item:part"));
            Assert.IsTrue(NeiBridge.ReadInput(_log) is { Order: false, Modal: true, BlocksClick: true });
            provider.OverlayActive = false;
            Assert.IsFalse(NeiBridge.ReadInput(_log).BlocksToggle);
        }

        [TestMethod]
        [DataRow("otherProduct")]
        [DataRow("disabled")]
        [DataRow("otherProvider")]
        [DataRow("removed")]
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
                case "otherProduct":
                    window.ChangeProduct("liquid:part");
                    break;
                case "removed": Chainloader.PluginInfos.Remove(Guid); break;
                case "disabled": provider.OverlayActive = false; break;
                case "otherProvider": Chainloader.PluginInfos[Guid] = (BepInEx.BaseUnityPlugin)new Provider(window); break;
                case "otherWindow": provider.ReplaceWindow(); break;
                case "otherHost": provider.IsNativeInventory = false; break;
                case "otherModal": window.Review(1); window.Confirm(); window.Finish(); window.Lookup("item:part", false); break;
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
            CollectionAssert.AreEqual(new[] { "backpack", "refresh", "quantity:item:part:1" }, window.Events);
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
    internal sealed class BookmarkLookup
    {
        internal (string, bool)? Last;
        private void Lookup(string id, bool usage, BookmarkItemData? data)
        {
            Assert.IsNull(data);
            Last = (id, usage);
        }
    }

    internal sealed class ContentsLookup
    {
        internal (string, bool)? Last;
        private void Lookup(string id, bool usage, string[]? contents)
        {
            Assert.IsNull(contents);
            Last = (id, usage);
        }
    }

    internal static class QuantityApi
    {
        public static int ApiVersion => 1;
        public static bool IsAvailable => true;
        public static bool TryOpenOrderQuantity(string outputId, int quantity, out string? reason)
        {
            reason = null;
            return outputId == "liquid:part" && quantity == 250;
        }
    }

    internal static class ReviewOnlyApi
    {
        public static int ApiVersion => 1;
        public static bool IsAvailable => true;
        public static bool TryRequestOrder(string outputId, int quantity, out string? reason) =>
            throw new AssertFailedException("Do not skip quantity selection.");
    }

    internal static class MalformedQuantityApi
    {
        public static int ApiVersion => 1;
        public static bool IsAvailable => true;
        public static bool TryOpenOrderQuantity(string outputId, int quantity, ref string? reason) => true;
        public static bool TryRequestOrder(string outputId, int quantity, out string? reason) =>
            throw new AssertFailedException("A malformed quantity API is not a legacy provider.");
    }

    internal static class OrderApi
    {
        public static int ApiVersion { get; set; } = 1;
        public static bool IsAvailable { get; set; } = true;
        internal static string? Rejection { get; set; }
        internal static bool ChooseRecipe { get; set; }
        internal static NeiWindow? Window { get; set; }

        public static bool TryRequestOrder(string outputId, int quantity, out string? reason) =>
            throw new AssertFailedException("Review must follow the player's edit in NEI.");

        public static bool TryOpenOrderQuantity(string outputId, int quantity, out string? reason) =>
            throw new AssertFailedException("Never retry or bypass interactive ordering on 0.18.");

        public static bool TryOpenOrder(string outputId, out string? reason) =>
            throw new AssertFailedException("Bind the explicit quantity overload.");

        public static bool TryOpenOrder(string outputId, int quantity, out string? reason)
        {
            Window!.Events.Add($"{(ChooseRecipe ? "choose" : "quantity")}:{outputId}:{quantity}");
            reason = Rejection;
            if (reason != null) return false;
            if (ChooseRecipe) Window.ChoosePattern(outputId);
            else Window.SelectQuantity(outputId);
            return true;
        }

        internal static void Reset()
        {
            ApiVersion = 1;
            IsAvailable = true;
            Window = null;
            Rejection = null;
            ChooseRecipe = false;
        }
    }

    internal sealed class Provider(NeiWindow window) : BepInEx.BaseUnityPlugin
    {
        private NeiWindow _window = window;
        internal void ReplaceWindow() => _window = new NeiWindow();
        private bool _backpack;
        internal bool OverlayActive { get; set; } = true;
        internal bool OwnsKeyboard { get; set; }
        internal bool OwnsPointer { get; set; }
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
            OrderApi.Window = _window;
        }
        internal PinyinSearch Pinyin { get; } = new();
        internal bool LanguageReady { get; set; } = true;
        internal bool Chinese => LanguageReady ? true : throw new InvalidOperationException("Language not initialized");
    }

    internal sealed class NeiWindow
    {
        private readonly Catalog _catalog = new();
        private RecipePatternLibrary? _orderPatterns;
        private RecipePatternLibrary QueryPatterns => _orderPatterns ??= new();
        private readonly DescriptionSearchIndex _descriptionIndex = new();
        internal CatalogItem Art => _catalog.Art;
        internal RecipePatternLibrary? Library => _orderPatterns;
        internal List<string> Events { get; } = new();
        internal bool AcceptsMiddleOrder { get; set; } = true;
        private string? _orderProduct;
        private string? _awaitingOrderPattern;
        private bool _producing;
        internal bool OrderMode { get; private set; }
        internal bool ModalOpen => OrderMode || LookedUp != null;
        internal void ChangeProduct(string? id) => _orderProduct = id;
        private bool OrderLibraryVisible { get; set; }
        internal void ShowLibrary()
        {
            OrderMode = OrderLibraryVisible = true;
            _orderProduct = null; // NEI keeps _awaitingOrderPattern until DrawPatternLibrary.
        }
        internal void Back()
        {
            Events.Add("back");
            Assert.IsTrue(OrderMode);
            Assert.IsNull(_orderProduct);
            OrderMode = OrderLibraryVisible = false;
        }
        private int? _reviewedAmount;
        internal void Review(int amount) => _reviewedAmount = amount;
        internal void BackToQuantity() => _reviewedAmount = null;
        internal void Confirm()
        {
            Assert.IsNotNull(_reviewedAmount);
            Events.Add($"start:{_orderProduct}:{_reviewedAmount}");
            Cancel();
            _producing = true;
        }
        internal void Cancel()
        {
            Assert.IsNotNull(_orderProduct);
            OrderMode = false;
            _orderProduct = null;
        }
        internal void Finish()
        {
            Assert.IsTrue(_producing);
            _producing = false;
        }
        internal (string, bool)? LookedUp { get; private set; }
        internal void ChoosePattern(string id)
        {
            OrderMode = true;
            _awaitingOrderPattern = id;
        }
        internal void SelectQuantity(string id)
        {
            OrderMode = true;
            _awaitingOrderPattern = null;
            _orderProduct = id;
        }
        internal void Lookup(string id, bool usage) => LookedUp = (id, usage);
        internal void LookupShortcut(string id, bool usage, BookmarkItemData? data) =>
            throw new AssertFailedException("Ordinary lookup must not request container inspection.");
        internal void PublishExpandedDescription() => _descriptionIndex.Text = "filter";
    }

    internal sealed class BookmarkItemData;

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
        internal static RecipePatternLibrary OpenLocal() => throw new AssertFailedException("Use the read-only snapshot.");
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
