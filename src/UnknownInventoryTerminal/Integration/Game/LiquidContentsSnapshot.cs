// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace UnknownInventoryTerminal
{
    internal static class LiquidContentsSnapshot
    {
        internal static string? CaptureKey(Item item)
        {
            if (!item.TryGetComponent<WaterContainerItem>(out var liquid)) return null;
            var amounts = new SortedDictionary<string, double>(StringComparer.Ordinal);
            if (liquid.stack != null)
                foreach (var stack in liquid.stack)
                {
                    if (stack == null || !(stack.amount > 0f) || float.IsInfinity(stack.amount) ||
                        string.IsNullOrEmpty(stack.liquidId)) continue;
                    amounts.TryGetValue(stack.liquidId, out var amount);
                    amounts[stack.liquidId] = amount + stack.amount;
                }

            // Stack order is immaterial. Preserve each component's amount, not the rounded UI total.
            return string.Concat(amounts.Select(pair => pair.Key.Length.ToString(CultureInfo.InvariantCulture) + ":" +
                pair.Key + BitConverter.DoubleToInt64Bits(pair.Value).ToString("X16", CultureInfo.InvariantCulture)));
        }
    }
}
