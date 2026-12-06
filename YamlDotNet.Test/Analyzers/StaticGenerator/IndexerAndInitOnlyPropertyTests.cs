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

using System.Collections.Generic;
using System.Linq;
using Xunit;
using YamlDotNet.Serialization;

namespace YamlDotNet.Test.Analyzers.StaticGenerator
{
    public class IndexerAndInitOnlyPropertyTests
    {
        [Fact]
        public void TypeWithIndexerDoesNotExposeTheIndexerAsAProperty()
        {
            var inspector = new StaticContext().GetTypeInspector();

            var properties = inspector.GetProperties(typeof(TypeWithIndexer), null).ToList();

            Assert.DoesNotContain(properties, p => p.Name.Contains("this"));
            Assert.Equal(["Name", "Other"], properties.Select(p => p.Name));
            Assert.Single(inspector.GetProperties(typeof(TypeWithIndexerOnly), null));
        }

        [Fact]
        public void TypeWithIndexerSerializesAndDeserializesItsProperties()
        {
            var serializer = new StaticSerializerBuilder(new StaticContext()).Build();
            var deserializer = new StaticDeserializerBuilder(new StaticContext()).Build();

            var value = new TypeWithIndexer { Name = "hello", Other = 42 };
            var yaml = serializer.Serialize(value);
            Assert.Equal("Name: hello\r\nOther: 42\r\n".NormalizeNewLines(), yaml.NormalizeNewLines());

            var actual = deserializer.Deserialize<TypeWithIndexer>(yaml);
            Assert.Equal("hello", actual.Name);
            Assert.Equal(42, actual.Other);
            Assert.Null(actual["hello"]);
        }

        [Fact]
        public void IndexerKeyIsNotTreatedAsAPropertyWhenDeserializing()
        {
            var deserializer = new StaticDeserializerBuilder(new StaticContext()).IgnoreUnmatchedProperties().Build();

            var actual = deserializer.Deserialize<TypeWithIndexer>("Name: hello\r\nthis[]: ignored\r\n");

            Assert.Equal("hello", actual.Name);
        }

#if NET6_0_OR_GREATER
        [Fact]
        public void InitOnlyPropertyIsReadOnlyInTheTypeInspector()
        {
            var inspector = new StaticContext().GetTypeInspector();

            Assert.False(inspector.GetProperty(typeof(TypeWithInitOnlyProperty), null, "InitOnly", false, false).CanWrite);
            Assert.True(inspector.GetProperty(typeof(TypeWithInitOnlyProperty), null, "Settable", false, false).CanWrite);
        }

        [Fact]
        public void InitOnlyPropertyIsSerializedButNotWrittenDuringDeserialization()
        {
            var serializer = new StaticSerializerBuilder(new StaticContext()).Build();
            var deserializer = new StaticDeserializerBuilder(new StaticContext()).Build();

            var value = new TypeWithInitOnlyProperty { InitOnly = "from-object", Settable = 7 };
            var yaml = serializer.Serialize(value);
            Assert.Equal("InitOnly: from-object\r\nSettable: 7\r\n".NormalizeNewLines(), yaml.NormalizeNewLines());

            // An explicitly supplied init-only property is ignored, preserving its initializer value.
            var actual = deserializer.Deserialize<TypeWithInitOnlyProperty>(
                "InitOnly: from-yaml\r\nSettable: 9\r\n");
            Assert.Equal("initialized", actual.InitOnly);
            Assert.Equal(9, actual.Settable);

            // An omitted init-only property also keeps its initializer value.
            var actualWithoutInitOnly = deserializer.Deserialize<TypeWithInitOnlyProperty>("Settable: 9\r\n");
            Assert.Equal("initialized", actualWithoutInitOnly.InitOnly);
            Assert.Equal(9, actualWithoutInitOnly.Settable);
        }

        [Fact]
        public void SerializingWithEnsureRoundtripSkipsTheInitOnlyProperty()
        {
            var serializer = new StaticSerializerBuilder(new StaticContext()).EnsureRoundtrip().Build();

            var yaml = serializer.Serialize(new TypeWithInitOnlyProperty { InitOnly = "from-object", Settable = 7 });

            Assert.Equal("Settable: 7\r\n".NormalizeNewLines(), yaml.NormalizeNewLines());
        }
#endif
    }

    [YamlSerializable]
    public class TypeWithIndexer
    {
        private readonly Dictionary<string, string> values = [];

        public string Name { get; set; }

        public int Other { get; set; }

        public string this[string key]
        {
            get => values.TryGetValue(key, out var value) ? value : null;
            set => values[key] = value;
        }
    }

    [YamlSerializable]
    public class TypeWithIndexerOnly
    {
        private readonly Dictionary<string, string> values = [];

        public string Child { get; set; } = "child";

        public string this[string key]
        {
            get => values.TryGetValue(key, out var value) ? value : null;
            set => values[key] = value;
        }
    }

#if NET6_0_OR_GREATER
    [YamlSerializable]
    public class TypeWithInitOnlyProperty
    {
        public string InitOnly { get; init; } = "initialized";

        public int Settable { get; set; }
    }
#endif
}
