// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;

namespace UnknownInventoryTerminal.Core
{
    /// <summary>Extensible search. Call on the Unity main thread, including registration and disposal.</summary>
    public sealed class SearchRegistry
    {
        private Registration[] _matchers = Array.Empty<Registration>();
        private readonly Action<Exception>? _onFailure;

        /// <summary>Creates an independent search registry.</summary>
        /// <param name="onFailure">Optional diagnostic sink, called once when a failing matcher is disabled.</param>
        public SearchRegistry(Action<Exception>? onFailure = null) { _onFailure = onFailure; }

        /// <summary>Adds an OR matcher for each query term, such as pinyin matching of the display name.</summary>
        /// <param name="matcher">Returns true when the item matches the supplied term.</param>
        /// <returns>A registration token; dispose it to unregister when the caller unloads.</returns>
        public IDisposable RegisterMatcher(Func<InventoryEntry, string, bool> matcher)
        {
            var registration = new Registration(this, matcher ?? throw new ArgumentNullException(nameof(matcher)));
            // Copy on registration, not once for every missed term. A matcher can dispose
            // itself or add another provider while the current term is being evaluated.
            Array.Resize(ref _matchers, _matchers.Length + 1);
            _matchers[_matchers.Length - 1] = registration;
            return registration;
        }

        /// <summary>Tests name, ID, container and optional providers. Use | for OR and whitespace for AND.</summary>
        /// <param name="entry">Item projection to test.</param>
        /// <param name="query">Case-insensitive terms. An empty query matches all. Prefix a term with * to search only IDs.</param>
        /// <returns>True if every term in at least one alternative matches.</returns>
        public bool Matches(InventoryEntry entry, string? query) => Compile(query)(entry);

        internal Func<InventoryEntry, bool> Compile(string? query)
        {
            if (string.IsNullOrWhiteSpace(query)) return MatchAll;
            var alternatives = new List<(string Text, bool IdOnly)[]>();
            foreach (var part in query!.Split('|'))
            {
                var words = part.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length == 0) continue;
                var terms = new (string, bool)[words.Length];
                for (int i = 0; i < words.Length; i++)
                    terms[i] = words[i][0] == '*' ? (words[i].Substring(1), true) : (words[i], false);
                alternatives.Add(terms);
            }
            if (alternatives.Count == 0) return MatchAll;
            return entry =>
            {
                if (entry == null) throw new ArgumentNullException(nameof(entry));
                foreach (var terms in alternatives)
                {
                    bool match = true;
                    foreach (var term in terms)
                    {
                        if (term.IdOnly ? Contains(entry.TypeId, term.Text) : MatchesTerm(entry, term.Text)) continue;
                        match = false;
                        break;
                    }
                    if (match) return true;
                }
                return false;
            };
        }

        private static bool MatchAll(InventoryEntry entry) => entry != null ? true : throw new ArgumentNullException(nameof(entry));

        private bool MatchesTerm(InventoryEntry entry, string term)
        {
            if (Contains(entry.DisplayName, term) || Contains(entry.TypeId, term) || Contains(entry.ContainerName, term)) return true;
            foreach (var provider in _matchers)
            {
                if (provider.Disabled) continue;
                try { if (provider.Matcher(entry, term)) return true; }
                catch (Exception ex)
                {
                    provider.Disabled = true;
                    _onFailure?.Invoke(ex);
                }
            }
            return false;
        }

        private static bool Contains(string value, string term) => value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        private sealed class Registration : IDisposable
        {
            internal readonly Func<InventoryEntry, string, bool> Matcher;
            internal bool Disabled;
            private readonly SearchRegistry _owner;
            internal Registration(SearchRegistry owner, Func<InventoryEntry, string, bool> matcher) { _owner = owner; Matcher = matcher; }
            public void Dispose()
            {
                Disabled = true;
                _owner._matchers = Array.FindAll(_owner._matchers, other => other != this);
            }
        }
    }

    /// <summary>Public search integration point, available without referencing Unity or the plugin assembly.</summary>
    public static class SearchApi
    {
        private static string _query = "";
        /// <summary>Registry used by the terminal. Register additional matching rules on the Unity main thread.</summary>
        public static SearchRegistry Matchers { get; } = new SearchRegistry();
        /// <summary>Gets or sets the terminal query. Set from the Unity main thread; null becomes empty.</summary>
        public static string Query { get => _query; set => _query = value ?? ""; }
    }
}
