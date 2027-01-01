// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CUCoreLib.Registries;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace UnknownInventoryTerminal
{
    // One scratch buffer per inventory scan. Never retain native components in a published key.
    internal sealed class ItemStateSnapshot
    {
        private readonly List<MonoBehaviour> _components = new();
        private readonly StringBuilder _key = new();
        private readonly HashSet<Item> _parents = new();
        private readonly Dictionary<Item, string> _children = new();

        internal string Capture(Item item, string? liquidContents, string? previous = null)
        {
            if (_children.TryGetValue(item, out var cached)) return cached;
            var container = item.container;
            List<string>? contents = null;
            if (container)
            {
                // Read descendants first so a nested bag cannot overwrite the parent's scratch buffer.
                if (!_parents.Add(item)) return "cycle:" + GameInventoryAdapter.Key(item);
                foreach (var child in GameInventoryAdapter.DirectItems(container))
                {
                    if (!child.TryGetParentContainer(out var parent) || parent != container) continue;
                    var state = Capture(child, LiquidContentsSnapshot.CaptureKey(child));
                    _children[child] = state;
                    (contents ??= new List<string>()).Add(state);
                }
                _parents.Remove(item);
                contents?.Sort(StringComparer.Ordinal);
            }

            _key.Clear();
            Text(item.id);
            Number(item.condition);
            Flag(item.favourited);
            Text(item.label);
            Integer(item.colorSwatch);
            Text(item.nameAppend);
            Flag(item.canGetWet);
            Number(item.wetTime);
            Number(item.decayMultiplier);

            // Read item data, not transforms, owner IDs, animation timers or UI state.
            item.GetComponents(_components);
            foreach (var component in _components)
            {
                switch (component)
                {
                    case AmmoScript ammo:
                        _key.Append('A');
                        Integer((int)ammo.itemType); Integer((int)ammo.ammoType);
                        Integer(ammo.rounds); Integer(ammo.maxRounds);
                        break;
                    case GunScript gun:
                        _key.Append('G');
                        Integer((int)gun.ammoType); Integer((int)gun.roundInChamber);
                        Integer((int)gun.firingMode); Integer((int)gun.feedType);
                        Integer(gun.roundsInMag); Integer(gun.magCapacity);
                        Flag(gun.hasMag); Flag(gun.safe); Flag(gun.racked); Flag(gun.firingPinStruck);
                        break;
                    case BatteryItem battery:
                        _key.Append('B');
                        Text(battery.batteryType); Number(battery.maxCharge); Number(battery.maxAllowedCharge);
                        Flag(battery.batteryWasFavourited); Integer((int)battery.preset);
                        break;
                    case LightItem light: _key.Append('L'); Flag(light.shouldEnable); break;
                    case FlareScript flare: _key.Append('F'); Flag(flare.activated); break;
                    case GeigerCounterAudio counter: _key.Append('R'); Flag(counter.active); break;
                    case EPdaScript pda:
                        _key.Append('P'); Integer(pda.savedIndex); Flag(pda.hasBeenRead);
                        break;
                    case NonDescriptCan can:
                        _key.Append('N');
                        Number(can.waterValue); Number(can.fatValue); Number(can.foodValue);
                        Number(can.happinessValue); Number(can.sicknessValue);
                        Integer(can.liquidIds?.Count ?? -1);
                        if (can.liquidIds != null) foreach (var id in can.liquidIds) Text(id);
                        Integer(can.liquidWeights?.Count ?? -1);
                        if (can.liquidWeights != null) foreach (var weight in can.liquidWeights) Number(weight);
                        break;
                    case CustomItemBehaviour custom:
                        _key.Append('X'); Integer(custom.state);
                        CustomData(item, custom.data);
                        break;
                }
            }
            if (ItemRegistry.TryGetCustomInfo(item, out _))
            {
                _key.Append('M');
                CustomData(item, ItemRegistry.GetAllCustomData(item));
            }
            if (container)
            {
                _key.Append('C');
                Number(container!.maxWeight); Number(container.maxWeightPerItem); Number(container.encumberanceMult);
                Integer(container.tagRestriction?.Length ?? -1);
                if (container.tagRestriction != null) foreach (var tag in container.tagRestriction) Text(tag);
                Integer(contents?.Count ?? 0);
                if (contents != null) foreach (var child in contents) Text(child);
            }
            // Include the liquid amount even when this key is embedded in its parent's contents.
            Text(liquidContents);
            if (previous != null && _key.Length == previous.Length)
            {
                int i = 0;
                while (i < previous.Length && previous[i] == _key[i]) i++;
                if (i == previous.Length) return previous;
            }
            return _key.ToString();
        }

        private void CustomData(Item item, object? value)
        {
            try
            {
                AppendToken(value == null ? JValue.CreateNull() : JToken.FromObject(value));
            }
            catch (Exception)
            {
                // An opaque mod value must not merge two potentially different items or abort the scan.
                _key.Append('?'); Text(GameInventoryAdapter.Key(item));
            }
        }

        private void AppendToken(JToken token)
        {
            Integer((int)token.Type);
            if (token is JObject obj)
            {
                Integer(obj.Count);
                foreach (var property in obj.Properties().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    Text(property.Name);
                    AppendToken(property.Value);
                }
            }
            else if (token is JArray array)
            {
                Integer(array.Count);
                foreach (var element in array) AppendToken(element);
            }
            else Text(token.ToString(Newtonsoft.Json.Formatting.None));
        }

        // Fixed-width hex preserves every bit, including fractional condition and wetness.
        private void Integer(int value)
        {
            const string digits = "0123456789abcdef";
            for (int shift = 28; shift >= 0; shift -= 4) _key.Append(digits[(value >> shift) & 15]);
        }

        private void Number(float value) => Integer(BitConverter.SingleToInt32Bits(value));
        private void Flag(bool value) => _key.Append(value ? '1' : '0');
        private void Text(string? value)
        {
            Integer(value?.Length ?? -1);
            _key.Append(value);
        }
    }
}
