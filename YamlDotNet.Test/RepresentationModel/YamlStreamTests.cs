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
using System.IO;
using System.Linq;
using System.Text;
using FluentAssertions;
using Xunit;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.RepresentationModel;
using YamlDotNet.Serialization;

namespace YamlDotNet.Test.RepresentationModel
{
    public class YamlStreamTests
    {
        [Fact]
        public void LoadSimpleDocument()
        {
            var stream = new YamlStream();
            stream.Load(Yaml.ReaderFrom("02-scalar-in-imp-doc.yaml"));

            Assert.Single(stream.Documents);
            Assert.IsType<YamlScalarNode>(stream.Documents[0].RootNode);
            Assert.Equal("a scalar", ((YamlScalarNode)stream.Documents[0].RootNode).Value);
            Assert.Equal(YamlNodeType.Scalar, stream.Documents[0].RootNode.NodeType);
        }

        [Theory]
        [InlineData("&a [*a]")]
        [InlineData("?\n  key: &id1\n    recursion: *id1\n: foo")]
        public void AccessingAllNodesOnInfinitelyRecursiveDocumentThrows(string yaml)
        {
            var stream = new YamlStream();
            stream.Load(Yaml.ParserForText(yaml));

            var accessAllNodes = new Action(() => stream.Documents.Single().AllNodes.ToList());

            accessAllNodes.Should().Throw<MaximumRecursionLevelReachedException>("because the document is infinitely recursive.");
        }

        [Theory]
        [InlineData("&a [*a]")]
        [InlineData("?\n  key: &id1\n    recursion: *id1\n: foo")]
        public void InfinitelyRecursiveNodeToStringSucceeds(string yaml)
        {
            var stream = new YamlStream();
            stream.Load(Yaml.ParserForText(yaml));

            var toString = stream.Documents.Single().RootNode.ToString();

            toString.Should().Contain("WARNING! INFINITE RECURSION!");
        }

        [Fact]
        public void BackwardAliasReferenceWorks()
        {
            var stream = new YamlStream();
            stream.Load(Yaml.ReaderFrom("backwards-alias.yaml"));

            Assert.Single(stream.Documents);
            Assert.IsType<YamlSequenceNode>(stream.Documents[0].RootNode);

            var sequence = (YamlSequenceNode)stream.Documents[0].RootNode;
            Assert.Equal(3, sequence.Children.Count);

            Assert.Equal("a scalar", ((YamlScalarNode)sequence.Children[0]).Value);
            Assert.Equal("another scalar", ((YamlScalarNode)sequence.Children[1]).Value);
            Assert.Equal("a scalar", ((YamlScalarNode)sequence.Children[2]).Value);
            Assert.Same(sequence.Children[0], sequence.Children[2]);
        }

        [Fact]
        public void ForwardAliasReferenceWorks()
        {
            var stream = new YamlStream();
            stream.Load(Yaml.ReaderFrom("forward-alias.yaml"));

            Assert.Single(stream.Documents);
            Assert.IsType<YamlSequenceNode>(stream.Documents[0].RootNode);

            var sequence = (YamlSequenceNode)stream.Documents[0].RootNode;
            Assert.Equal(3, sequence.Children.Count);

            Assert.Equal("a scalar", ((YamlScalarNode)sequence.Children[0]).Value);
            Assert.Equal("another scalar", ((YamlScalarNode)sequence.Children[1]).Value);
            Assert.Equal("a scalar", ((YamlScalarNode)sequence.Children[2]).Value);
            Assert.Same(sequence.Children[0], sequence.Children[2]);
        }

        [Theory]
        [InlineData("B: !!null ", "", ScalarStyle.Plain, false)]
        [InlineData("B: ", "", ScalarStyle.Plain, true)]
        [InlineData("B: abc", "abc", ScalarStyle.Plain, true)]
        [InlineData("B: ~", "~", ScalarStyle.Plain, true)]
        [InlineData("B: Null", "Null", ScalarStyle.Plain, true)]
        [InlineData("B: ''", "", ScalarStyle.SingleQuoted, true)]
        [InlineData("B: 'Null'", "Null", ScalarStyle.SingleQuoted, true)]
        public void ImplicitNullRoundtrips(string yaml, string value, ScalarStyle style, bool implicitPlain)
        {
            //load
            var stream = new YamlStream();
            stream.Load(new StringReader(yaml));
            var mapping = (YamlMappingNode)stream.Documents[0].RootNode;
            var map = mapping.Children[0];

            var yamlValue = (YamlScalarNode)map.Value;
            Assert.Equal(value, yamlValue.Value);

            var emitter = new RoundTripNullTestEmitter(implicitPlain, style);
            yamlValue.Emit(emitter, null);

            var stringWriter = new StringWriter();
            new YamlStream(stream.Documents).Save(stringWriter);
            Assert.Equal($@"{yaml}
...".NormalizeNewLines(),
stringWriter.ToString().NormalizeNewLines().TrimNewLines());
        }

        [Fact]
        public void EmptyScalarsAreEmptySingleQuoted()
        {
            var stringWriter = new StringWriter();
            var rootNode = new YamlMappingNode();
            rootNode.Children.Add(new YamlScalarNode("test"), new YamlScalarNode(""));
            var document = new YamlDocument(rootNode);
            var yamlStream = new YamlStream(document);
            yamlStream.Save(stringWriter);
            var actual = stringWriter.ToString().NormalizeNewLines();
            var expected = "test: ''\r\n...\r\n".NormalizeNewLines();
            Assert.Equal(expected, actual);
        }

        [Fact]
        public void NullScalarsAreEmptyPlain()
        {
            var stringWriter = new StringWriter();
            var rootNode = new YamlMappingNode();
            rootNode.Children.Add(new YamlScalarNode("test"), new YamlScalarNode(null));
            var document = new YamlDocument(rootNode);
            var yamlStream = new YamlStream(document);
            yamlStream.Save(stringWriter);
            var actual = stringWriter.ToString().NormalizeNewLines();
            var expected = "test: \r\n...\r\n".NormalizeNewLines();
            Assert.Equal(expected, actual);
        }

        [Fact]
        public void RoundtripExample1()
        {
            RoundtripTest("01-directives.yaml");
        }

        [Fact]
        public void RoundtripExample2()
        {
            RoundtripTest("02-scalar-in-imp-doc.yaml");
        }

        [Fact]
        public void RoundtripExample3()
        {
            RoundtripTest("03-scalar-in-exp-doc.yaml");
        }

        [Fact]
        public void RoundtripExample4()
        {
            RoundtripTest("04-scalars-in-multi-docs.yaml");
        }

        [Fact]
        public void RoundtripExample5()
        {
            RoundtripTest("06-float-tag.yaml");
        }

        [Fact]
        public void RoundtripExample6()
        {
            RoundtripTest("06-float-tag.yaml");
        }

        [Fact]
        public void RoundtripExample7()
        {
            RoundtripTest("07-scalar-styles.yaml");
        }

        [Fact]
        public void RoundtripExample8()
        {
            RoundtripTest("08-flow-sequence.yaml");
        }

        [Fact]
        public void RoundtripExample9()
        {
            RoundtripTest("09-flow-mapping.yaml");
        }

        [Fact]
        public void RoundtripExample10()
        {
            RoundtripTest("10-mixed-nodes-in-sequence.yaml");
        }

        [Fact]
        public void RoundtripExample11()
        {
            RoundtripTest("11-mixed-nodes-in-mapping.yaml");
        }

        [Fact]
        public void RoundtripExample12()
        {
            RoundtripTest("12-compact-sequence.yaml");
        }

        [Fact]
        public void RoundtripExample13()
        {
            RoundtripTest("13-compact-mapping.yaml");
        }

        [Fact]
        public void RoundtripExample14()
        {
            RoundtripTest("14-mapping-wo-indent.yaml");
        }

        [Fact]
        public void RoundtripBackreference()
        {
            RoundtripTest("backreference.yaml");
        }

        [Fact]
        public void FailBackreference()
        {
            RoundtripTest("fail-backreference.yaml");
        }

        [Fact]
        public void Roundtrip32BitsUnicodeEscape()
        {
            RoundtripTest("unicode-32bits-escape.yaml");
        }

        [Fact]
        public void AnchorsOverwriting()
        {
            RoundtripTest("anchors-overwriting.yaml");
        }

        [Fact]
        public void AllAliasesMustBeResolved()
        {
            var original = new YamlStream();
            Assert.Throws<AnchorNotFoundException>(() => original.Load(Yaml.ReaderFrom("invalid-reference.yaml")));
        }

        [Fact]
        public void CanReadValueWithQuotes()
        {
            var yamlStream = new YamlStream();
            yamlStream.Load(Yaml.ParserForText("description: -\"\" should be zero"));
            var nodes = yamlStream.Documents.Single().AllNodes.ToArray();
            Assert.Equal("description", nodes[1].ToString());
            Assert.Equal("-\"\" should be zero", nodes[2].ToString());
        }

        [Fact]
        public void RecursiveStackOverflow_StopAt100()
        {
            var untrustedYaml = new string('[', 101) + new string(']', 101);
            var stream = new YamlStream();
            Assert.Throws<InvalidOperationException>(() => stream.Load(new StringReader(untrustedYaml)));
        }

        [Fact]
        public void RecursiveStackOverflow_Allow100()
        {
            var untrustedYaml = new string('[', 100) + new string(']', 100);
            var stream = new YamlStream();
            stream.Load(new StringReader(untrustedYaml));
        }

        [Fact]
        public void EqualityOnCyclicDocumentsTerminatesAndPreservesSemantics()
        {
            // Loading documents with self-referencing anchors produces cyclic node graphs.
            // Comparing them must terminate (instead of overflowing the stack) while still
            // detecting differences that lie outside the cycle.
            const string cyclic = """
                  ? &a [*a]
                  : value
                  """;

            var first = new YamlStream();
            first.Load(new StringReader(cyclic));

            var second = new YamlStream();
            second.Load(new StringReader(cyclic));

            var differing = new YamlStream();
            differing.Load(new StringReader("""
                  ? &a [*a]
                  : other
                  """));

            first.Documents[0].RootNode.Equals(second.Documents[0].RootNode).Should().BeTrue();
            first.Documents[0].RootNode.Equals(first.Documents[0].RootNode).Should().BeTrue();
            first.Documents[0].RootNode.Equals(differing.Documents[0].RootNode).Should().BeFalse("the values differ outside the cycle");
        }

        [Fact]
        public void EqualityOnAcyclicDocumentsRemainsStructural()
        {
            // Regression guard: the cycle-guarded comparison must not alter ordinary semantics.
            var first = new YamlStream();
            first.Load(new StringReader("- 1\n- [2, 3]\n- {k: v}\n"));

            var same = new YamlStream();
            same.Load(new StringReader("- 1\n- [2, 3]\n- {k: v}\n"));

            var different = new YamlStream();
            different.Load(new StringReader("- 1\n- [2, 4]\n- {k: v}\n"));

            first.Documents[0].RootNode.Equals(same.Documents[0].RootNode).Should().BeTrue();
            first.Documents[0].RootNode.Equals(different.Documents[0].RootNode).Should().BeFalse();
        }

        [Theory]
        [InlineData("a: 1\na: 2\n")]
        [InlineData("root:\n  a: 1\n  a: 2\n")]
        [InlineData("- a: 1\n  a: 2\n")]
        [InlineData("x: &k a\n*k : 1\na: 2\n")]
        [InlineData("*k : 1\na: 2\nx: &k a\n")]
        public void DuplicateKeysThrowByDefault(string yaml)
        {
            var stream = new YamlStream();

            var load = new Action(() => stream.Load(new StringReader(yaml)));

            load.Should().Throw<YamlException>().WithMessage("*Duplicate key a*");
        }

        [Fact]
        public void DuplicateKeysThrowWhenDeserializingAMappingNode()
        {
            var deserialize = new Action(() => new DeserializerBuilder().Build().Deserialize<YamlMappingNode>("a: 1\na: 2\n"));

            deserialize.Should().Throw<YamlException>().WithMessage("*Duplicate key a*");
        }

        [Theory]
        [InlineData("a: 1\na: 2\n")]
        [InlineData("a: 1\nb: 2\na: 3\nc: 4\nb: 5\na: 6\n")]
        [InlineData("root:\n  a: 1\n  b: 2\n  a: 3\n")]
        [InlineData("- a: 1\n  a: 2\n- b: 1\n  b: 2\n")]
        [InlineData("a:\n  b: 1\n  b: 2\na:\n  b: 3\n  b: 4\n")]
        // Aliases to anchors that are already defined
        [InlineData("a: &v 1\na: *v\na: *v\n")]
        [InlineData("&k a: 1\n*k: 2\nb: 3\n*k: 4\n")]
        public void DuplicateKeysAreSavedInOrderWhenAllowed(string yaml)
        {
            var stream = LoadWithDuplicateKeys(yaml);

            Assert.Equal(yaml + "...\n", SaveWithoutAssigningAnchors(stream));
        }

        [Theory]
        // Values
        [InlineData("a: *v\na: *w\nb: *v\nx: &v 1\ny: &w 2\n", "a=1;a=2;b=1;x=1;y=2", "a=2;b=1;x=1;y=2")]
        // Keys
        [InlineData("*k : 1\nb: 2\n*k : 3\nx: &k a\n", "a=1;b=2;a=3;x=a", "a=3;b=2;x=a")]
        // Keys that are repeated only once the alias is resolved
        [InlineData("*k : 1\na: 2\nx: &k a\n", "a=1;a=2;x=a", "a=2;x=a")]
        // Both
        [InlineData("*k : *v\n*k : *w\nx: &k a\ny: &v 1\nz: &w 2\n", "a=1;a=2;x=a;y=1;z=2", "a=2;x=a;y=1;z=2")]
        // Inside of a repeated key
        [InlineData("? &s [*k]\n: 1\n? *s\n: 2\nx: &k a\n", "[ a ]=1;[ a ]=2;x=a", "[ a ]=2;x=a")]
        public void ForwardAliasesAreResolvedAmongDuplicateKeys(string yaml, string expectedPairs, string expectedChildren)
        {
            var stream = LoadWithDuplicateKeys(yaml);

            var mapping = (YamlMappingNode)stream.Documents[0].RootNode;
            Assert.Equal(expectedPairs, Format(mapping));
            Assert.Equal(expectedChildren, Format(mapping.Children));

            var reloaded = LoadWithDuplicateKeys(SaveWithoutAssigningAnchors(stream));
            Assert.Equal(expectedPairs, Format((YamlMappingNode)reloaded.Documents[0].RootNode));
        }

        [Fact]
        public void ForwardAliasesCanBeKeysWhenDuplicateKeysAreNotAllowed()
        {
            var stream = new YamlStream();
            stream.Load(new StringReader("*k : *v\nb: 2\nx: &k a\ny: &v 1\n"));

            Assert.Equal("a=1;b=2;x=a;y=1", Format((YamlMappingNode)stream.Documents[0].RootNode));
        }

        [Fact]
        public void DuplicateKeysAreKeptWhenSavingAssignsAnchors()
        {
            var stream = LoadWithDuplicateKeys("a: 1\nb: 2\na: 3\n");

            var output = new StringWriter();
            stream.Save(output);

            var reloaded = LoadWithDuplicateKeys(output.ToString());
            Assert.Equal("a=1;b=2;a=3", Format((YamlMappingNode)reloaded.Documents[0].RootNode));
        }

        [Fact]
        public void ChildrenHoldTheLastValueOfDuplicateKeys()
        {
            var mapping = LoadMappingWithDuplicateKeys("a: 1\nb: 2\na: 3\n");

            Assert.Equal(2, mapping.Children.Count);
            Assert.Equal("3", (string)mapping.Children["a"]);
            Assert.Equal("3", (string)mapping["a"]);
            Assert.Equal("a=3;b=2", Format(mapping.Children));
            Assert.Equal(new[] { "a", "b" }, mapping.Children.Keys.Select(k => (string)k));
            Assert.Equal(new[] { "3", "2" }, mapping.Children.Values.Select(v => (string)v));
            Assert.Equal("a=1;b=2;a=3", Format(mapping));
        }

        public static IEnumerable<object[]> ChildrenEdits()
        {
            object[] Edit(string name, Action<YamlDotNet.Helpers.IOrderedDictionary<YamlNode, YamlNode>> edit, string expectedPairs, string expectedChildren) =>
                new object[] { name, edit, expectedPairs, expectedChildren };

            // The initial pairs are a=1;b=2;a=3;c=4
            yield return Edit("add", c => c.Add("d", "5"), "a=1;b=2;a=3;c=4;d=5", "a=3;b=2;c=4;d=5");
            yield return Edit("set repeated key", c => c["a"] = "5", "a=1;b=2;a=5;c=4", "a=5;b=2;c=4");
            yield return Edit("set unique key", c => c["b"] = "5", "a=1;b=5;a=3;c=4", "a=3;b=5;c=4");
            yield return Edit("set new key", c => c["d"] = "5", "a=1;b=2;a=3;c=4;d=5", "a=3;b=2;c=4;d=5");
            yield return Edit("remove repeated key", c => c.Remove("a"), "b=2;c=4", "b=2;c=4");
            yield return Edit("remove unique key", c => c.Remove("b"), "a=1;a=3;c=4", "a=3;c=4");
            yield return Edit("remove missing key", c => c.Remove("d"), "a=1;b=2;a=3;c=4", "a=3;b=2;c=4");
            yield return Edit("remove then add", c => { c.Remove("a"); c.Add("a", "5"); }, "b=2;c=4;a=5", "b=2;c=4;a=5");
            yield return Edit("remove at", c => c.RemoveAt(0), "b=2;c=4", "b=2;c=4");
            yield return Edit("insert first", c => c.Insert(0, "d", "5"), "d=5;a=1;b=2;a=3;c=4", "d=5;a=3;b=2;c=4");
            yield return Edit("insert in the middle", c => c.Insert(2, "d", "5"), "a=1;b=2;a=3;d=5;c=4", "a=3;b=2;d=5;c=4");
            yield return Edit("insert last", c => c.Insert(3, "d", "5"), "a=1;b=2;a=3;c=4;d=5", "a=3;b=2;c=4;d=5");
            yield return Edit("set value by index", c => c[0] = new KeyValuePair<YamlNode, YamlNode>("a", "5"), "a=1;b=2;a=5;c=4", "a=5;b=2;c=4");
            yield return Edit("set key by index", c => c[0] = new KeyValuePair<YamlNode, YamlNode>("d", "5"), "d=5;b=2;c=4", "d=5;b=2;c=4");
            yield return Edit("clear", c => c.Clear(), "", "");
        }

        [Theory]
        [MemberData(nameof(ChildrenEdits))]
        public void ChildrenEditsAreSavedWhenThereAreDuplicateKeys(string name, Action<YamlDotNet.Helpers.IOrderedDictionary<YamlNode, YamlNode>> edit, string expectedPairs, string expectedChildren)
        {
            var stream = LoadWithDuplicateKeys("a: 1\nb: 2\na: 3\nc: 4\n");
            var mapping = (YamlMappingNode)stream.Documents[0].RootNode;

            edit(mapping.Children);

            Assert.True(expectedChildren == Format(mapping.Children), $"{name}: {Format(mapping.Children)}");
            var reloaded = LoadWithDuplicateKeys(SaveWithoutAssigningAnchors(stream));
            Assert.Equal(expectedPairs, Format((YamlMappingNode)reloaded.Documents[0].RootNode));
        }

        [Fact]
        public void FailedChildrenEditsChangeNothingWhenThereAreDuplicateKeys()
        {
            var mapping = LoadMappingWithDuplicateKeys("a: 1\nb: 2\na: 3\n");

            Assert.Throws<ArgumentException>(() => mapping.Add("a", "5"));
            Assert.Throws<ArgumentException>(() => mapping.Children.Insert(0, "b", "5"));
            Assert.Throws<ArgumentException>(() => mapping.Children[0] = new KeyValuePair<YamlNode, YamlNode>("b", "5"));
            Assert.Throws<ArgumentOutOfRangeException>(() => mapping.Children.Insert(3, "d", "5"));

            Assert.Equal("a=1;b=2;a=3", Format(mapping));
            Assert.Equal("a=3;b=2", Format(mapping.Children));
            Assert.False(mapping.Children.ContainsKey("d"));
        }

        [Theory]
        [InlineData("? &m\n  a: 1\n  a: 2\n  *m : 3\n: 4\n? *m\n: 5\n")]
        [InlineData("? &m\n  a: 1\n  a: 2\n  [*m]: 3\n: 4\n? *m\n: 5\n")]
        public void DuplicateKeysCanContainThemselves(string yaml)
        {
            var mapping = LoadMappingWithDuplicateKeys(yaml);

            Assert.Equal(new[] { "4", "5" }, mapping.Select(p => (string)p.Value));
            Assert.Equal("5", (string)Assert.Single(mapping.Children).Value);
            Assert.True(mapping.Equals(mapping));
        }

        [Theory]
        [InlineData("? &s [*k]\n: 1\n? *s\n: 2\nx: &k a\n")]
        [InlineData("? [*k]\n: 1\n? [*k]\n: 2\nx: &k a\n")]
        [InlineData("? [*k]\n: 1\n? [a]\n: 2\nx: &k a\n")]
        public void ChildrenCanBeEditedWhenDuplicateKeysContainForwardAliases(string yaml)
        {
            var mapping = LoadMappingWithDuplicateKeys(yaml);
            var key = new YamlSequenceNode("a");

            Assert.Equal("[ a ]=2;x=a", Format(mapping.Children));
            mapping.Children[key] = "3";
            Assert.Equal("[ a ]=1;[ a ]=3;x=a", Format(mapping));
            Assert.True(mapping.Children.Remove(key));
            Assert.Equal("x=a", Format(mapping));
        }

        [Fact]
        public void ChildrenCanBeEditedByIndexAfterAKeyIsRenamed()
        {
            var mapping = LoadMappingWithDuplicateKeys("a: 1\na: 2\nb: 3\nc: 4\n");
            ((YamlScalarNode)mapping.Children[1].Key).Value = "renamed";
            ((YamlScalarNode)mapping.Children[2].Key).Value = "renamed too";

            mapping.Children[1] = new KeyValuePair<YamlNode, YamlNode>("d", "5");
            Assert.Equal("a=1;a=2;d=5;renamed too=4", Format(mapping));
            Assert.Equal("a=2;d=5;renamed too=4", Format(mapping.Children));

            mapping.Children.RemoveAt(2);
            Assert.Equal("a=1;a=2;d=5", Format(mapping));
            Assert.Equal("a=2;d=5", Format(mapping.Children));
        }

        [Fact]
        public void EveryPairOfDuplicateKeysIsTraversed()
        {
            var stream = LoadWithDuplicateKeys("a: 1\nb: 2\na: 3\n");
            var root = stream.Documents[0].RootNode;
            var expected = new[] { "a", "1", "b", "2", "a", "3" };

            Assert.Equal(expected, root.AllNodes.OfType<YamlScalarNode>().Select(n => n.Value));
            Assert.Equal("{ { a, 1 }, { b, 2 }, { a, 3 } }", root.ToString());

            var visitor = new YamlDocumentStructureBuilder();
            stream.Accept(visitor);
            Assert.Equal(expected, visitor.Events.Where(e => e.Type == YamlNodeEventType.Scalar).Select(e => e.Value));

#pragma warning disable CS0618 // The obsolete visitor is still supported
            var obsoleteVisitor = new ObsoleteScalarVisitor();
            stream.Accept(obsoleteVisitor);
            Assert.Equal(expected, obsoleteVisitor.Values);
#pragma warning restore CS0618
        }

        [Theory]
        [InlineData("a: 1\nb: 2\na: 3\n", true)]
        [InlineData("b: 2\na: 1\na: 3\n", true)]
        [InlineData("a: 3\nb: 2\na: 1\n", false)]
        [InlineData("a: 0\nb: 2\na: 3\n", false)]
        [InlineData("a: 1\na: 1\nb: 2\na: 3\n", false)]
        [InlineData("a: 3\nb: 2\n", false)]
        public void EqualityConsidersEveryPairOfDuplicateKeys(string otherYaml, bool expected)
        {
            var mapping = LoadMappingWithDuplicateKeys("a: 1\nb: 2\na: 3\n");
            var other = LoadMappingWithDuplicateKeys(otherYaml);

            Assert.Equal(expected, mapping.Equals(other));
            Assert.Equal(expected, other.Equals(mapping));
        }

        private static YamlStream LoadWithDuplicateKeys(string yaml)
        {
            var stream = new YamlStream { AllowDuplicateKeys = true };
            stream.Load(new StringReader(yaml));
            return stream;
        }

        private static YamlMappingNode LoadMappingWithDuplicateKeys(string yaml)
        {
            return (YamlMappingNode)LoadWithDuplicateKeys(yaml).Documents[0].RootNode;
        }

        private static string SaveWithoutAssigningAnchors(YamlStream stream)
        {
            var output = new StringWriter();
            stream.Save(output, assignAnchors: false);
            return output.ToString().NormalizeNewLines();
        }

        private static string Format(IEnumerable<KeyValuePair<YamlNode, YamlNode>> pairs)
        {
            return string.Join(";", pairs.Select(p => $"{p.Key}={p.Value}"));
        }

        private void RoundtripTest(string yamlFileName)
        {
            var original = new YamlStream();
            original.Load(Yaml.ReaderFrom(yamlFileName));

            var buffer = new StringBuilder();
            original.Save(new StringWriter(buffer));

            var final = new YamlStream();
            final.Load(new StringReader(buffer.ToString()));

            var originalBuilder = new YamlDocumentStructureBuilder();
            original.Accept(originalBuilder);

            var finalBuilder = new YamlDocumentStructureBuilder();
            final.Accept(finalBuilder);

            Assert.Equal(originalBuilder.Events.Count, finalBuilder.Events.Count);

            for (var i = 0; i < originalBuilder.Events.Count; ++i)
            {
                var originalEvent = originalBuilder.Events[i];
                var finalEvent = finalBuilder.Events[i];

                Assert.Equal(originalEvent.Type, finalEvent.Type);
                Assert.Equal(originalEvent.Value, finalEvent.Value);
            }
        }

#pragma warning disable CS0618 // The obsolete visitor is still supported
        private class ObsoleteScalarVisitor : YamlVisitor
        {
            public List<string> Values { get; } = new List<string>();

            protected override void Visit(YamlScalarNode scalar)
            {
                Values.Add(scalar.Value);
            }
        }
#pragma warning restore CS0618

        private class YamlDocumentStructureBuilder : YamlVisitorBase
        {
            private readonly List<YamlNodeEvent> events = new List<YamlNodeEvent>();

            public IList<YamlNodeEvent> Events
            {
                get
                {
                    return events;
                }
            }

            public override void Visit(YamlScalarNode scalar)
            {
                events.Add(new YamlNodeEvent(YamlNodeEventType.Scalar, scalar.Anchor, scalar.Tag, scalar.Value));
            }

            public override void Visit(YamlSequenceNode sequence)
            {
                events.Add(new YamlNodeEvent(YamlNodeEventType.SequenceStart, sequence.Anchor, sequence.Tag, null));
                base.Visit(sequence);
                events.Add(new YamlNodeEvent(YamlNodeEventType.SequenceEnd, sequence.Anchor, sequence.Tag, null));
            }

            public override void Visit(YamlMappingNode mapping)
            {
                events.Add(new YamlNodeEvent(YamlNodeEventType.MappingStart, mapping.Anchor, mapping.Tag, null));
                base.Visit(mapping);
                events.Add(new YamlNodeEvent(YamlNodeEventType.MappingEnd, mapping.Anchor, mapping.Tag, null));
            }
        }

        private class YamlNodeEvent
        {
            public YamlNodeEventType Type { get; }
            public AnchorName Anchor { get; }
            public TagName Tag { get; }
            public string Value { get; }

            public YamlNodeEvent(YamlNodeEventType type, AnchorName anchor, TagName tag, string value)
            {
                Type = type;
                Anchor = anchor;
                Tag = tag;
                Value = value;
            }
        }

        private enum YamlNodeEventType
        {
            SequenceStart,
            SequenceEnd,
            MappingStart,
            MappingEnd,
            Scalar,
        }

        private class RoundTripNullTestEmitter : IEmitter
        {
            private readonly bool enforceImplicit;
            private readonly ScalarStyle style;

            public RoundTripNullTestEmitter(bool enforceImplicit, ScalarStyle style)
            {
                this.enforceImplicit = enforceImplicit;
                this.style = style;
            }

            public void Emit(ParsingEvent @event)
            {
                Assert.Equal(EventType.Scalar, @event.Type);
                Assert.IsType<Scalar>(@event);
                var scalar = (Scalar)@event;

                Assert.Equal(style, scalar.Style);
                if (enforceImplicit)
                {
                    Assert.True(scalar.IsPlainImplicit);
                }
                else
                {
                    Assert.False(scalar.IsPlainImplicit);
                }

                Assert.False(scalar.IsQuotedImplicit);
            }
        }
    }
}
