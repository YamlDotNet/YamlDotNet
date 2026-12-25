// This file is part of YamlDotNet - A .NET library for YAML.
// Copyright (c) Antoine Aubry and contributors
//
// Permission is hereby granted, free of charge, to any person obtaining a copy of
// this software and associated documentation files (the "Software"), to deal in
// the Software without restriction, including without limitation the rights to
// use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies
// of the Software, and to permit persons to whom the Software is furnished to do
// so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using YamlDotNet.Helpers;

namespace YamlDotNet.RepresentationModel
{
    /// <summary>
    /// The children of a <see cref="YamlMappingNode" /> that has repeated keys.
    /// </summary>
    /// <remarks>
    /// <see cref="Pairs" /> has every pair. The dictionary is a view of it with a single entry for each key,
    /// at the position of the first occurrence of the key, and with its last value.
    /// Every change made to the dictionary is also made to <see cref="Pairs" />.
    /// </remarks>
    internal sealed class DuplicateKeyChildren : IOrderedDictionary<YamlNode, YamlNode>
    {
        private readonly List<KeyValuePair<YamlNode, YamlNode>> pairs;
        private readonly Helpers.OrderedDictionary<YamlNode, YamlNode> uniqueChildren = [];

        public DuplicateKeyChildren(List<KeyValuePair<YamlNode, YamlNode>> pairs)
        {
            this.pairs = pairs;

            // Setting an existing key of an OrderedDictionary is O(n), so find the last pair of each key first.
            var indexes = new Dictionary<YamlNode, int>();
            var lastPairs = new List<KeyValuePair<YamlNode, YamlNode>>();
            foreach (var pair in pairs)
            {
                if (indexes.TryGetValue(pair.Key, out var index))
                {
                    lastPairs[index] = pair;
                }
                else
                {
                    indexes.Add(pair.Key, lastPairs.Count);
                    lastPairs.Add(pair);
                }
            }

            foreach (var pair in lastPairs)
            {
                uniqueChildren.Add(pair);
            }
        }

        /// <summary>
        /// Gets every pair, in order.
        /// </summary>
        public IEnumerable<KeyValuePair<YamlNode, YamlNode>> Pairs => pairs;

        public YamlNode this[YamlNode key]
        {
            get => uniqueChildren[key];
            set
            {
                if (uniqueChildren.ContainsKey(key))
                {
                    uniqueChildren[key] = value;
                    pairs[pairs.FindLastIndex(pair => pair.Key.Equals(key))] = new KeyValuePair<YamlNode, YamlNode>(key, value);
                }
                else
                {
                    Add(key, value);
                }
            }
        }

        public KeyValuePair<YamlNode, YamlNode> this[int index]
        {
            get => uniqueChildren[index];
            set
            {
                var replacedKey = uniqueChildren[index].Key;
                if (replacedKey.Equals(value.Key))
                {
                    this[value.Key] = value.Value;
                }
                else
                {
                    // Insert first, because it throws if there is already another entry with that key.
                    Insert(index, value.Key, value.Value);
                    RemoveAt(index + 1);
                }
            }
        }

        public ICollection<YamlNode> Keys => uniqueChildren.Keys;

        public ICollection<YamlNode> Values => uniqueChildren.Values;

        public int Count => uniqueChildren.Count;

        public bool IsReadOnly => false;

        public void Add(YamlNode key, YamlNode value) => Add(new KeyValuePair<YamlNode, YamlNode>(key, value));

        public void Add(KeyValuePair<YamlNode, YamlNode> item)
        {
            uniqueChildren.Add(item);
            pairs.Add(item);
        }

        public void Insert(int index, YamlNode key, YamlNode value)
        {
            var pairIndex = pairs.Count;
            if (index != uniqueChildren.Count)
            {
                var nextKey = uniqueChildren[index].Key;
                pairIndex = pairs.FindIndex(pair => pair.Key.Equals(nextKey));
            }

            uniqueChildren.Insert(index, key, value);
            pairs.Insert(pairIndex, new KeyValuePair<YamlNode, YamlNode>(key, value));
        }

        public bool Remove(YamlNode key)
        {
            if (!uniqueChildren.Remove(key))
            {
                return false;
            }

            pairs.RemoveAll(pair => pair.Key.Equals(key));
            return true;
        }

        public bool Remove(KeyValuePair<YamlNode, YamlNode> item) => Remove(item.Key);

        public void RemoveAt(int index)
        {
            // Do not look up the key, because its hash code changes if the node is modified.
            var key = uniqueChildren[index].Key;
            uniqueChildren.RemoveAt(index);
            pairs.RemoveAll(pair => pair.Key.Equals(key));
        }

        public void Clear()
        {
            uniqueChildren.Clear();
            pairs.Clear();
        }

        public bool Contains(KeyValuePair<YamlNode, YamlNode> item) => uniqueChildren.Contains(item);

        public bool ContainsKey(YamlNode key) => uniqueChildren.ContainsKey(key);

        public void CopyTo(KeyValuePair<YamlNode, YamlNode>[] array, int arrayIndex) => uniqueChildren.CopyTo(array, arrayIndex);

        // The BCL of the older targets has no nullability annotations on this method.
#pragma warning disable CS8767
        public bool TryGetValue(YamlNode key, [MaybeNullWhen(false)] out YamlNode value) => uniqueChildren.TryGetValue(key, out value);
#pragma warning restore CS8767

        public IEnumerator<KeyValuePair<YamlNode, YamlNode>> GetEnumerator() => uniqueChildren.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
