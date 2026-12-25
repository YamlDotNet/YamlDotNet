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

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Core.ObjectPool;
using YamlDotNet.Helpers;
using YamlDotNet.Serialization;
using static YamlDotNet.Core.HashCode;

namespace YamlDotNet.RepresentationModel
{
    /// <summary>
    /// Represents a mapping node in the YAML document.
    /// </summary>
    public sealed class YamlMappingNode : YamlNode, IEnumerable<KeyValuePair<YamlNode, YamlNode>>, IYamlConvertible
    {
        /// <summary>
        /// A <see cref="Helpers.OrderedDictionary{TKey, TValue}" />, unless keys are repeated,
        /// in which case it is a <see cref="DuplicateKeyChildren" />.
        /// </summary>
        private IOrderedDictionary<YamlNode, YamlNode> children = new Helpers.OrderedDictionary<YamlNode, YamlNode>();

        /// <summary>
        /// Gets the children of the current node.
        /// </summary>
        /// <value>The children.</value>
        /// <remarks>
        /// If the node was loaded with <see cref="YamlStream.AllowDuplicateKeys" />, a repeated key has a single
        /// entry here, at the position of its first occurrence and with its last value. Enumerate the node itself
        /// to get every pair. Changes made here also apply to those pairs: setting the value of a repeated key
        /// replaces its last pair, and removing the key removes all its pairs.
        /// </remarks>
        public IOrderedDictionary<YamlNode, YamlNode> Children
        {
            get
            {
                return children;
            }
        }

        /// <summary>
        /// Gets every pair of the mapping, in order, including those that have a repeated key.
        /// </summary>
        private IEnumerable<KeyValuePair<YamlNode, YamlNode>> Pairs
        {
            get
            {
                return children is DuplicateKeyChildren duplicateKeyChildren ? duplicateKeyChildren.Pairs : children;
            }
        }

        /// <summary>
        /// Gets or sets the maximum depth for reading the mapping node.
        /// </summary>
        public int MaxDepth { get; set; } = DocumentLoadingState.MaxReadDepthDefault;

        /// <summary>
        /// Gets or sets the style of the node.
        /// </summary>
        /// <value>The style.</value>
        public MappingStyle Style { get; set; }

        /// <summary>
        /// Initializes a new instance of the <see cref="YamlMappingNode"/> class.
        /// </summary>
        internal YamlMappingNode(IParser parser, DocumentLoadingState state)
        {
            Load(parser, state);
        }

        private void Load(IParser parser, DocumentLoadingState state)
        {
            var mapping = parser.Consume<MappingStart>();
            Load(mapping, state);
            Style = mapping.Style;

            var hasUnresolvedAliases = false;
            List<KeyValuePair<YamlNode, YamlNode>>? pairsWithDuplicates = null;
            while (!parser.TryConsume<MappingEnd>(out var _))
            {
                var key = ParseNode(parser, state);
                var value = ParseNode(parser, state);

                AddLoadedPair(key, value, state, ref pairsWithDuplicates);

                hasUnresolvedAliases |= key is YamlAliasNode || value is YamlAliasNode;

                // Resolving an alias inside of a key changes its hash code, and can make it equal to another key,
                // so the children have to be collected again afterwards for repeated keys to be recognized.
                hasUnresolvedAliases |= state.AllowDuplicateKeys && !(key is YamlScalarNode);
            }

            if (pairsWithDuplicates != null)
            {
                children = new DuplicateKeyChildren(pairsWithDuplicates);
            }

            if (hasUnresolvedAliases)
            {
                state.AddNodeWithUnresolvedAliases(this);
            }
        }

        /// <summary>
        /// Adds a pair to <see cref="children" />. From the first repeated key on, if those are allowed,
        /// the pairs are collected in <paramref name="pairsWithDuplicates" /> instead.
        /// </summary>
        private void AddLoadedPair(YamlNode key, YamlNode value, DocumentLoadingState state, ref List<KeyValuePair<YamlNode, YamlNode>>? pairsWithDuplicates)
        {
            if (pairsWithDuplicates == null)
            {
                if (TryAddChild(key, value))
                {
                    return;
                }

                if (!state.AllowDuplicateKeys)
                {
                    throw new YamlException(key.Start, key.End, $"Duplicate key {key}");
                }

                pairsWithDuplicates = new List<KeyValuePair<YamlNode, YamlNode>>(Pairs);
            }

            pairsWithDuplicates.Add(new KeyValuePair<YamlNode, YamlNode>(key, value));
        }

        private bool TryAddChild(YamlNode key, YamlNode value)
        {
            if (children is Helpers.OrderedDictionary<YamlNode, YamlNode> uniqueChildren)
            {
                return uniqueChildren.TryAdd(key, value);
            }

            if (children.ContainsKey(key))
            {
                return false;
            }

            children.Add(key, value);
            return true;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="YamlMappingNode"/> class.
        /// </summary>
        public YamlMappingNode()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="YamlMappingNode"/> class.
        /// </summary>
        public YamlMappingNode(params KeyValuePair<YamlNode, YamlNode>[] children)
            : this((IEnumerable<KeyValuePair<YamlNode, YamlNode>>)children)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="YamlMappingNode"/> class.
        /// </summary>
        public YamlMappingNode(IEnumerable<KeyValuePair<YamlNode, YamlNode>> children)
        {
            foreach (var child in children)
            {
                this.children.Add(child);
            }
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="YamlMappingNode"/> class.
        /// </summary>
        /// <param name="children">A sequence of <see cref="YamlNode"/> where even elements are keys and odd elements are values.</param>
        public YamlMappingNode(params YamlNode[] children)
            : this((IEnumerable<YamlNode>)children)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="YamlMappingNode"/> class.
        /// </summary>
        /// <param name="children">A sequence of <see cref="YamlNode"/> where even elements are keys and odd elements are values.</param>
        public YamlMappingNode(IEnumerable<YamlNode> children)
        {
            using var enumerator = children.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var key = enumerator.Current;
                if (!enumerator.MoveNext())
                {
                    throw new ArgumentException("When constructing a mapping node with a sequence, the number of elements of the sequence must be even.");
                }

                Add(key, enumerator.Current);
            }
        }

        /// <summary>
        /// Adds the specified mapping to the <see cref="Children"/> collection.
        /// </summary>
        /// <param name="key">The key node.</param>
        /// <param name="value">The value node.</param>
        public void Add(YamlNode key, YamlNode value)
        {
            children.Add(key, value);
        }

        /// <summary>
        /// Adds the specified mapping to the <see cref="Children"/> collection.
        /// </summary>
        /// <param name="key">The key node.</param>
        /// <param name="value">The value node.</param>
        public void Add(string key, YamlNode value)
        {
            children.Add(new YamlScalarNode(key), value);
        }

        /// <summary>
        /// Adds the specified mapping to the <see cref="Children"/> collection.
        /// </summary>
        /// <param name="key">The key node.</param>
        /// <param name="value">The value node.</param>
        public void Add(YamlNode key, string value)
        {
            children.Add(key, new YamlScalarNode(value));
        }

        /// <summary>
        /// Adds the specified mapping to the <see cref="Children"/> collection.
        /// </summary>
        /// <param name="key">The key node.</param>
        /// <param name="value">The value node.</param>
        public void Add(string key, string value)
        {
            children.Add(new YamlScalarNode(key), new YamlScalarNode(value));
        }

        /// <summary>
        /// Resolves the aliases that could not be resolved when the node was created.
        /// </summary>
        /// <param name="state">The state of the document.</param>
        internal override void ResolveAliases(DocumentLoadingState state)
        {
            // Aliases are resolved by position, because looking up a key would not be reliable:
            // it can be repeated, and its hash code changes when the aliases that it contains are resolved.
            var resolvedPairs = new List<KeyValuePair<YamlNode, YamlNode>>();
            foreach (var entry in Pairs)
            {
                resolvedPairs.Add(new KeyValuePair<YamlNode, YamlNode>(
                    ResolveAlias(entry.Key, state),
                    ResolveAlias(entry.Value, state)
                ));
            }

            children = new Helpers.OrderedDictionary<YamlNode, YamlNode>();
            List<KeyValuePair<YamlNode, YamlNode>>? pairsWithDuplicates = null;
            foreach (var entry in resolvedPairs)
            {
                AddLoadedPair(entry.Key, entry.Value, state, ref pairsWithDuplicates);
            }

            if (pairsWithDuplicates != null)
            {
                children = new DuplicateKeyChildren(pairsWithDuplicates);
            }
        }

        private static YamlNode ResolveAlias(YamlNode node, DocumentLoadingState state)
        {
            // TODO: The representation model should be redesigned, because here the anchor could be null but that would be invalid YAML
            return node is YamlAliasNode
                ? state.GetNode(node.Anchor!, node.Start, node.End)
                : node;
        }

        /// <summary>
        /// Saves the current node to the specified emitter.
        /// </summary>
        /// <param name="emitter">The emitter where the node is to be saved.</param>
        /// <param name="state">The state.</param>
        internal override void Emit(IEmitter emitter, EmitterState state)
        {
            emitter.Emit(new MappingStart(Anchor, Tag, true, Style));
            foreach (var entry in Pairs)
            {
                entry.Key.Save(emitter, state);
                entry.Value.Save(emitter, state);
            }
            emitter.Emit(new MappingEnd());
        }

        /// <summary>
        /// Accepts the specified visitor by calling the appropriate Visit method on it.
        /// </summary>
        /// <param name="visitor">
        /// A <see cref="IYamlVisitor"/>.
        /// </param>
        public override void Accept(IYamlVisitor visitor)
        {
            visitor.Visit(this);
        }

        /// <summary />
        /// <remarks>
        /// The comparison tolerates cyclic object graphs, which documents with self-referencing
        /// anchors can produce (e.g. <c>? &amp;a [*a]</c>): a pair of nodes that is already being
        /// compared on the current path is presumed equal instead of being descended into again,
        /// so the method always terminates instead of overflowing the stack. Differences outside
        /// the cycle are still detected.
        /// </remarks>
        public override bool Equals(object? obj)
        {
            return Equals(obj as YamlMappingNode, YamlNode.CreateComparisonPath());
        }

        internal override bool Equals(YamlNode? other, YamlNode.ComparisonPath path)
        {
            var otherMapping = other as YamlMappingNode;
            if (otherMapping == null
                || !Equals(Tag, otherMapping.Tag)
                || children.Count != otherMapping.children.Count)
            {
                return false;
            }

            if (!path.TryAdd(this, otherMapping))
            {
                // Cycle detected: this pair is already being compared further up the stack.
                // Presume equality so the comparison terminates (see YamlNode.ComparisonPath).
                return true;
            }

            try
            {
                if (children is DuplicateKeyChildren || otherMapping.children is DuplicateKeyChildren)
                {
                    return PairsEqual(otherMapping, path);
                }

                foreach (var entry in children)
                {
                    if (!otherMapping.children.TryGetValue(entry.Key, out var otherNode) || !entry.Value.Equals(otherNode, path))
                    {
                        return false;
                    }
                }
            }
            finally
            {
                path.Remove(this, otherMapping);
            }

            return true;
        }

        /// <summary>
        /// Compares every pair of two mappings that can have repeated keys. As for other mappings,
        /// the order of the keys is not significant, but the order of the values of a given key is.
        /// </summary>
        private bool PairsEqual(YamlMappingNode other, YamlNode.ComparisonPath path)
        {
            // Looking up a key starts a new comparison path, so a mapping that is part of
            // one of its own keys would otherwise be compared with itself endlessly.
            if (ReferenceEquals(this, other))
            {
                return true;
            }

            var otherValuesByKey = new Dictionary<YamlNode, Queue<YamlNode>>();
            foreach (var entry in other.Pairs)
            {
                if (!otherValuesByKey.TryGetValue(entry.Key, out var values))
                {
                    values = new Queue<YamlNode>();
                    otherValuesByKey.Add(entry.Key, values);
                }
                values.Enqueue(entry.Value);
            }

            foreach (var entry in Pairs)
            {
                if (!otherValuesByKey.TryGetValue(entry.Key, out var otherValues)
                    || otherValues.Count == 0
                    || !entry.Value.Equals(otherValues.Dequeue(), path))
                {
                    return false;
                }
            }

            return otherValuesByKey.Values.All(remaining => remaining.Count == 0);
        }

        /// <summary>
        /// Serves as a hash function for a particular type.
        /// </summary>
        /// <remarks>
        /// The computation tolerates cyclic object graphs, which documents with self-referencing
        /// anchors can produce (e.g. <c>? &amp;a [*a]</c>): a node that is already being hashed on
        /// the current path contributes a constant instead of being descended into again, so the
        /// method always terminates instead of overflowing the stack. Ancestor tracking discriminates
        /// nodes by reference identity and therefore never invokes a node's own (possibly recursive)
        /// hash code while computing this one.
        /// </remarks>
        /// <returns>
        /// A hash code for the current <see cref="T:System.Object"/>.
        /// </returns>
        public override int GetHashCode()
        {
            return GetHashCode(YamlNode.CreateAncestorTracker(), 0);
        }

        internal override int GetHashCode(HashSet<YamlNode> ancestors, int depth)
        {
            if (depth > YamlNode.MaximumRecursionLevel)
            {
                // Secondary safety valve, mirroring the AllNodes/ToString behavior: extraordinarily
                // deep graphs degrade to a constant instead of overflowing the stack.
                return 0;
            }

            if (!ancestors.Add(this))
            {
                // Cycle detected: this node is already on the path being computed. Treat the
                // back-edge as a constant so hashing terminates gracefully.
                return 0;
            }

            var hashCode = base.GetHashCode();

            try
            {
                foreach (var entry in Pairs)
                {
                    hashCode = CombineHashCodes(hashCode, entry.Key.GetHashCode(ancestors, depth + 1));
                    hashCode = entry.Value.Anchor.IsEmpty
                        ? CombineHashCodes(hashCode, entry.Value.GetHashCode(ancestors, depth + 1))
                        : CombineHashCodes(hashCode, entry.Value.Anchor);
                }
            }
            finally
            {
                ancestors.Remove(this);
            }

            return hashCode;
        }

        /// <summary>
        /// Recursively enumerates all the nodes from the document, starting on the current node,
        /// and throwing <see cref="MaximumRecursionLevelReachedException"/>
        /// if <see cref="RecursionLevel.Maximum"/> is reached.
        /// </summary>
        internal override IEnumerable<YamlNode> SafeAllNodes(RecursionLevel level)
        {
            level.Increment(Start, End);
            yield return this;
            foreach (var child in Pairs)
            {
                foreach (var node in child.Key.SafeAllNodes(level))
                {
                    yield return node;
                }
                foreach (var node in child.Value.SafeAllNodes(level))
                {
                    yield return node;
                }
            }
            level.Decrement();
        }

        /// <summary>
        /// Gets the type of node.
        /// </summary>
        public override YamlNodeType NodeType
        {
            get { return YamlNodeType.Mapping; }
        }

        /// <summary>
        /// Returns a <see cref="string"/> that represents this instance.
        /// </summary>
        /// <returns>
        /// A <see cref="string"/> that represents this instance.
        /// </returns>
        internal override string ToString(RecursionLevel level)
        {
            if (!level.TryIncrement())
            {
                return MaximumRecursionLevelReachedToStringValue;
            }

            using var textBuilder = StringBuilderPool.Rent();
            var text = textBuilder.Builder;
            text.Append("{ ");

            foreach (var child in Pairs)
            {
                if (text.Length > 2)
                {
                    text.Append(", ");
                }
                text.Append("{ ").Append(child.Key.ToString(level)).Append(", ").Append(child.Value.ToString(level)).Append(" }");
            }

            text.Append(" }");

            level.Decrement();

            return text.ToString();
        }

        #region IEnumerable<KeyValuePair<YamlNode,YamlNode>> Members

        /// <summary>
        /// Enumerates every pair of the mapping, in order. This is the same as enumerating <see cref="Children" />,
        /// unless the node was loaded with <see cref="YamlStream.AllowDuplicateKeys" /> and has repeated keys,
        /// in which case all their pairs are returned.
        /// </summary>
        public IEnumerator<KeyValuePair<YamlNode, YamlNode>> GetEnumerator()
        {
            return Pairs.GetEnumerator();
        }

        #endregion

        #region IEnumerable Members

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        #endregion

        void IYamlConvertible.Read(IParser parser, Type expectedType, ObjectDeserializer nestedObjectDeserializer)
        {
            Load(parser, new DocumentLoadingState(MaxDepth));
        }

        void IYamlConvertible.Write(IEmitter emitter, ObjectSerializer nestedObjectSerializer)
        {
            Emit(emitter, new EmitterState());
        }

        /// <summary>
        /// Creates a <see cref="YamlMappingNode" /> containing a key-value pair for each property of the specified object.
        /// </summary>
        public static YamlMappingNode FromObject(object mapping)
        {
            if (mapping == null)
            {
                throw new ArgumentNullException(nameof(mapping));
            }

            var result = new YamlMappingNode();
            foreach (var property in mapping.GetType().GetPublicProperties())
            {
                // CanRead == true => GetGetMethod() != null
                if (property.CanRead && property.GetGetMethod(false)!.GetParameters().Length == 0)
                {
                    var value = property.GetValue(mapping, null);
                    if (!(value is YamlNode valueNode))
                    {
                        var valueAsString = Convert.ToString(value, CultureInfo.InvariantCulture);
                        valueNode = valueAsString ?? string.Empty;
                    }
                    result.Add(property.Name, valueNode);
                }
            }
            return result;
        }
    }
}
