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
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.Callbacks;
using YamlDotNet.Serialization.NamingConventions;

namespace YamlDotNet.Test.Analyzers.StaticGenerator
{
    public class ObjectTests
    {
        [Fact]
        public void InheritedMembersWorks()
        {
            var deserializer = new StaticDeserializerBuilder(new StaticContext()).Build();
            var yaml = @"NotInherited: hello
Inherited: world
";
            var actual = deserializer.Deserialize<SerializedInheritedClass>(yaml);
            Assert.Equal("hello", actual.NotInherited);
            Assert.Equal("world", actual.Inherited);
            var serializer = new StaticSerializerBuilder(new StaticContext()).Build();
            var actualYaml = serializer.Serialize(actual);
            Assert.Equal(yaml.NormalizeNewLines().TrimNewLines(), actualYaml.NormalizeNewLines().TrimNewLines());
        }

        [Fact]
        public void RegularObjectWorks()
        {
            var deserializer = new StaticDeserializerBuilder(new StaticContext()).Build();
            var yaml = @"Prop1: hello
Prop2: 1
Hello: world
Inner:
  Prop1: a
  Prop2: 2
Nested:
  NestedProp: abc
DictionaryOfArrays:
  a:
  - 1
  b:
  - 2
SomeValue: ""abc""
SomeDictionary:
  a: 1
  b: 2
";
            var actual = deserializer.Deserialize<RegularObjectOuter>(yaml);
            Assert.Equal("hello", actual.Prop1);
            Assert.Equal(1, actual.Prop2);
            Assert.Equal("world", actual.Member);
            Assert.Equal("I am ignored", actual.Ignored);
            Assert.NotNull(actual.Inner);
            Assert.Equal("a", actual.Inner.Prop1);
            Assert.Equal(2, actual.Inner.Prop2);
            Assert.NotNull(actual.Nested);
            Assert.Equal("abc", actual.Nested.NestedProp);
            Assert.Equal("1", actual.DictionaryOfArrays["a"][0]);
            Assert.Equal("2", actual.DictionaryOfArrays["b"][0]);
            Assert.Equal("abc", actual.SomeValue);
            Assert.Equal("1", ((IDictionary<object, object>)actual.SomeDictionary)["a"]);
            Assert.Equal("2", ((IDictionary<object, object>)actual.SomeDictionary)["b"]);

            var serializer = new StaticSerializerBuilder(new StaticContext()).Build();
            var actualYaml = serializer.Serialize(actual);
            yaml = @"Prop1: hello
Prop2: 1
# A Description
Hello: ""world""
Inner:
  Prop1: a
  Prop2: 2
Nested:
  NestedProp: abc
DictionaryOfArrays:
  a:
  - 1
  b:
  - 2
SomeValue: abc
SomeDictionary:
  a: 1
  b: 2";
            Assert.Equal(yaml.NormalizeNewLines().TrimNewLines(), actualYaml.NormalizeNewLines().TrimNewLines());
        }

        [Fact]
        public void NestedTypeNamesArePreservedInGeneratedContext()
        {
            var value = new FixtureModels.ConfigurationAndAttributes.PropertyNameModel
            {
                Name = "nested",
                Kind = FixtureModels.ConfigurationAndAttributes.PropertyNameModel.ConfigurationKind.Second,
                Kinds = new List<FixtureModels.ConfigurationAndAttributes.PropertyNameModel.ConfigurationKind>
                {
                    FixtureModels.ConfigurationAndAttributes.PropertyNameModel.ConfigurationKind.First,
                    FixtureModels.ConfigurationAndAttributes.PropertyNameModel.ConfigurationKind.Second
                }
            };

            var serializer = new StaticSerializerBuilder(new StaticContext()).Build();
            var yaml = serializer.Serialize(value);

            var deserializer = new StaticDeserializerBuilder(new StaticContext()).Build();
            var actual = deserializer.Deserialize<FixtureModels.ConfigurationAndAttributes.PropertyNameModel>(yaml);

            Assert.Equal(value.Name, actual.Name);
            Assert.Equal(value.Kind, actual.Kind);
            Assert.Equal(value.Kinds, actual.Kinds);
        }

        [Fact]
        public void EnumerablesAreTreatedAsLists() => ExecuteListOverrideTest<EnumerableClass>();

        [Fact]
        public void CollectionsAreTreatedAsLists() => ExecuteListOverrideTest<CollectionClass>();

        [Fact]
        public void IListsAreTreatedAsLists() => ExecuteListOverrideTest<ListClass>();

        [Fact]
        public void ReadOnlyCollectionsAreTreatedAsLists() => ExecuteListOverrideTest<ReadOnlyCollectionClass>();

        [Fact]
        public void ReadOnlyListsAreTreatedAsLists() => ExecuteListOverrideTest<ReadOnlyListClass>();

        [Fact]
        public void IListAreTreatedAsLists()
        {
            var yaml = @"Test:
- value1
- value2
";
            var deserializer = new StaticDeserializerBuilder(new StaticContext()).Build();
            var actual = deserializer.Deserialize<CollectionClass>(yaml);
            Assert.NotNull(actual);
            Assert.IsType<List<string>>(actual.Test);
            Assert.Equal("value1", ((List<string>)actual.Test)[0]);
            Assert.Equal("value2", ((List<string>)actual.Test)[1]);
        }

        [Fact]
        public void CallbacksAreExecuted()
        {
            var yaml = "Test: Hi";
            var deserializer = new StaticDeserializerBuilder(new StaticContext()).Build();
            var test = deserializer.Deserialize<TestState>(yaml);

            Assert.Equal(1, test.OnDeserializedCallCount);
            Assert.Equal(1, test.OnDeserializingCallCount);

            var serializer = new StaticSerializerBuilder(new StaticContext()).Build();
            yaml = serializer.Serialize(test);
            Assert.Equal(1, test.OnSerializedCallCount);
            Assert.Equal(1, test.OnSerializingCallCount);
        }

        [Fact]
        public void NamingConventionAppliedToEnum()
        {
            var serializer = new StaticSerializerBuilder(new StaticContext()).WithEnumNamingConvention(CamelCaseNamingConvention.Instance).Build();
            ScalarStyle style = ScalarStyle.Plain;
            var serialized = serializer.Serialize(style);
            Assert.Equal("plain", serialized.TrimNewLines());
        }

        [Fact]
        public void NamingConventionAppliedToEnumWhenDeserializing()
        {
            var serializer = new StaticDeserializerBuilder(new StaticContext()).WithEnumNamingConvention(UnderscoredNamingConvention.Instance).Build();
            var yaml = "Double_Quoted";
            ScalarStyle expected = ScalarStyle.DoubleQuoted;
            var actual = serializer.Deserialize<ScalarStyle>(yaml);
            Assert.Equal(expected, actual);
        }

        [Fact]
        public void ReadOnlyDictionariesAreTreatedAsDictionaries()
        {
            var yaml = @"Test:
  a: b
  c: d
";
            var deserializer = new StaticDeserializerBuilder(new StaticContext()).Build();
            var actual = deserializer.Deserialize<ReadOnlyDictionaryClass>(yaml);
            Assert.NotNull(actual);
            Assert.IsType<Dictionary<string, string>>(actual.Test);
            var dictionary = (Dictionary<string, string>)actual.Test;
            Assert.Equal(2, dictionary.Count);
            Assert.Equal("b", dictionary["a"]);
            Assert.Equal("d", dictionary["c"]);

            var serializer = new StaticSerializerBuilder(new StaticContext()).Build();
            var roundTrip = deserializer.Deserialize<ReadOnlyDictionaryClass>(serializer.Serialize(actual));
            Assert.Equal("b", roundTrip.Test["a"]);
        }

        [Fact]
        public void InterfaceDictionariesAreDeserialized()
        {
            var yaml = "Test:\n  a: b\nNested:\n  42:\n    inner: value\n";
            var context = new StaticContext();
            var deserializer = new StaticDeserializerBuilder(context).Build();
            var actual = deserializer.Deserialize<InterfaceDictionaryClass>(yaml);

            Assert.IsType<Dictionary<string, string>>(actual.Test);
            Assert.Equal("b", actual.Test["a"]);
            Assert.IsType<Dictionary<int, IDictionary<string, string>>>(actual.Nested);
            Assert.Equal("value", actual.Nested[42]["inner"]);

            var serializer = new StaticSerializerBuilder(context).Build();
            var roundTrip = deserializer.Deserialize<InterfaceDictionaryClass>(serializer.Serialize(actual));
            Assert.Equal("b", roundTrip.Test["a"]);
            Assert.Equal("value", roundTrip.Nested[42]["inner"]);

            var root = deserializer.Deserialize<IDictionary<long, string>>("123: root\n");
            Assert.IsType<Dictionary<long, string>>(root);
            Assert.Equal("root", root[123]);
        }

        [Fact]
        public void GenericOnlyInterfaceDictionarySerializesAsMapping()
        {
            var model = new InterfaceDictionaryClass
            {
                Test = new GenericOnlyDictionary<string, string> { ["key"] = "value" },
                Nested = new Dictionary<int, IDictionary<string, string>>()
            };
            var context = new StaticContext();
            var yaml = new StaticSerializerBuilder(context).Build().Serialize(model);
            var actual = new StaticDeserializerBuilder(context).Build().Deserialize<InterfaceDictionaryClass>(yaml);

            Assert.Equal("value", actual.Test["key"]);
        }

        [Fact]
        public void ConverterAttributesArePreservedAndUsed()
        {
            var context = new StaticContext();
            var inspector = context.GetTypeInspector();
            var properties = inspector.GetProperties(typeof(AttributedConverterClass), null).ToArray();
            foreach (var name in new[] { "Value", "Field" })
            {
                var descriptor = properties.Single(p => p.Name == name);
                Assert.Equal(typeof(PrefixConverter<int>), descriptor.ConverterType);
                Assert.Equal(typeof(PrefixConverter<int>), descriptor.GetCustomAttribute<YamlConverterAttribute>().ConverterType);
                Assert.Equal(typeof(PrefixConverter<int>), inspector.GetProperty(typeof(AttributedConverterClass), null, name.ToLowerInvariant(), false, true).ConverterType);
            }

            var converter = new PrefixConverter<int>();
            var serializer = new StaticSerializerBuilder(context).WithTypeConverter(converter).Build();
            var deserializer = new StaticDeserializerBuilder(context).WithTypeConverter(converter).Build();
            var yaml = serializer.Serialize(new AttributedConverterClass { Value = "first", Field = "second" });
            Assert.Contains("# A description", yaml);
            Assert.Contains("alias: converted-first", yaml);
            Assert.Contains("converted-second", yaml);
            var actual = deserializer.Deserialize<AttributedConverterClass>(yaml);
            Assert.Equal("first", actual.Value);
            Assert.Equal("second", actual.Field);
        }

#if NET8_0_OR_GREATER
        [Fact]
        public void InitOnlyPropertiesAreReadableButNotWritable()
        {
            var context = new StaticContext();
            var inspector = context.GetTypeInspector();
            var property = inspector.GetProperty(typeof(InitOnlyClass), null, "Value", false, false);
            Assert.False(property.CanWrite);
            Assert.False(inspector.GetProperty(typeof(InitOnlyClass), null, "value", false, true).CanWrite);
            Assert.False(System.Linq.Enumerable.Single(inspector.GetProperties(typeof(InitOnlyClass), null), p => p.Name == "Value").CanWrite);
            Assert.True(inspector.GetProperty(typeof(InitOnlyClass), null, "Writable", false, false).CanWrite);
            Assert.False(inspector.GetProperty(typeof(InitOnlyStruct), null, "Value", false, false).CanWrite);
            Assert.False(inspector.GetProperty(typeof(RequiredInitOnlyClass), null, "Value", false, false).CanWrite);

            var serializer = new StaticSerializerBuilder(context).Build();
            Assert.Contains("Value: initial", serializer.Serialize(new InitOnlyClass()));
            Assert.Equal("Value: initial", serializer.Serialize(new InitOnlyStruct { Value = "initial" }).TrimNewLines());
            Assert.Equal("Value: initial", serializer.Serialize(new RequiredInitOnlyClass { Value = "initial" }).TrimNewLines());

            var actual = new StaticDeserializerBuilder(context).Build().Deserialize<InitOnlyClass>("Writable: changed");
            Assert.Equal("initial", actual.Value);
            Assert.Equal("changed", actual.Writable);
            Assert.Throws<YamlException>(() => new StaticDeserializerBuilder(context).Build().Deserialize<InitOnlyClass>("Value: changed"));
        }

        [Fact]
        public void RequiredMembersWork()
        {
            var deserializer = new StaticDeserializerBuilder(new StaticContext()).Build();
            var yaml = @"Name: hello
Value: 42
";
            var actual = deserializer.Deserialize<RequiredMemberClass>(yaml);
            Assert.Equal("hello", actual.Name);
            Assert.Equal(42, actual.Value);

            var serializer = new StaticSerializerBuilder(new StaticContext()).Build();
            var actualYaml = serializer.Serialize(actual);
            Assert.Equal(yaml.NormalizeNewLines().TrimNewLines(), actualYaml.NormalizeNewLines().TrimNewLines());
        }
#endif
        [Fact]
        public void ClosedNestedGenericTypesRoundTrip()
        {
            var model = new GenericHolder<GenericOuter<string>.Middle<int>.Inner<long>>
            {
                Value = new GenericOuter<string>.Middle<int>.Inner<long>
                {
                    OuterValue = "outer",
                    MiddleValue = 42,
                    InnerValue = 123
                }
            };
            var context = new StaticContext();
            var yaml = new StaticSerializerBuilder(context).Build().Serialize(model);
            var actual = new StaticDeserializerBuilder(context).Build()
                .Deserialize<GenericHolder<GenericOuter<string>.Middle<int>.Inner<long>>>(yaml);

            Assert.Equal("outer", actual.Value.OuterValue);
            Assert.Equal(42, actual.Value.MiddleValue);
            Assert.Equal(123, actual.Value.InnerValue);
        }

        [Fact]
        public void GenericArrayTypeArgumentsRetainTheirRank()
        {
            var context = new StaticContext();
            var value = new GenericEmpty<int[,]> { Name = "array" };
            var yaml = new StaticSerializerBuilder(context).Build().Serialize(value);
            var actual = new StaticDeserializerBuilder(context).Build().Deserialize<GenericEmpty<int[,]>>(yaml);

            Assert.Equal("array", actual.Name);
        }

#if NET6_0_OR_GREATER
        [Fact]
        public void EnumDeserializationUsesEnumMemberAttribute()
        {
            var deserializer = new StaticDeserializerBuilder(new StaticContext()).Build();
            var yaml = "goodbye";
            var actual = deserializer.Deserialize<EnumMemberedEnum>(yaml);
            Assert.Equal(EnumMemberedEnum.Hello, actual);
        }

        [Fact]
        public void EnumDeserializedUsesEnumNameWhenMemberIsEmpty()
        {
            var deserializer = new StaticDeserializerBuilder(new StaticContext()).Build();
            var yaml = "EmptyValue";
            var actual = deserializer.Deserialize<EnumMemberedEnum>(yaml);
            Assert.Equal(EnumMemberedEnum.EmptyValue, actual);
        }

        [Fact]
        public void EnumDeserializedUsesEnumNameWhenMemberIsNull()
        {
            var deserializer = new StaticDeserializerBuilder(new StaticContext()).Build();
            var yaml = "NullValue";
            var actual = deserializer.Deserialize<EnumMemberedEnum>(yaml);
            Assert.Equal(EnumMemberedEnum.NullValue, actual);
        }

        [Fact]
        public void EnumSerializationUsesEnumMemberAttribute()
        {
            var serializer = new StaticSerializerBuilder(new StaticContext()).Build();
            var actual = serializer.Serialize(EnumMemberedEnum.Hello);
            Assert.Equal("goodbye", actual.TrimNewLines());
        }

        [Fact]
        public void EnumSerializationUsesEnumMemberAttributeWithEmptyValue()
        {
            var serializer = new StaticSerializerBuilder(new StaticContext()).Build();
            var actual = serializer.Serialize(new EnumMemberedEnumHarness { Test = EnumMemberedEnum.EmptyValue });
            Assert.Equal("Test: ''", actual.TrimNewLines());
        }

        [Fact]
        public void EnumSerializationUsesEnumMemberAttributeWithNullValue()
        {
            var serializer = new StaticSerializerBuilder(new StaticContext()).Build();
            var actual = serializer.Serialize(EnumMemberedEnum.NullValue);
            Assert.Equal("NullValue", actual.TrimNewLines());
        }

        [YamlSerializable]
        public class EnumMemberedEnumHarness
        {
            public EnumMemberedEnum Test { get; set; }
        }

        [YamlSerializable]
        public enum EnumMemberedEnum
        {
            No = 0,

            [System.Runtime.Serialization.EnumMember(Value = "goodbye")]
            Hello = 1,

            [System.Runtime.Serialization.EnumMember(Value = "")]
            EmptyValue = 2,

            [System.Runtime.Serialization.EnumMember()]
            NullValue = 3
        }
#endif
        [Fact]
        public void ComplexTypeConverter_UsesSerializerToSerializeComplexTypes()
        {
            var serializer = new StaticSerializerBuilder(new StaticContext()).WithTypeConverter(new ComplexTypeConverter()).Build();
            var o = new ComplexType
            {
                InnerType1 = new InnerType
                {
                    Prop1 = "prop1",
                    Prop2 = "prop2"
                },
                InnerType2 = new InnerType
                {
                    Prop1 = "2.1",
                    Prop2 = "2.2"
                }
            };
            var actual = serializer.Serialize(o);
            var expected = @"inner.prop1: prop1
inner.prop2: prop2
prop2:
  Prop1: 2.1
  Prop2: 2.2".NormalizeNewLines();
            Assert.Equal(expected, actual.NormalizeNewLines().TrimNewLines());
        }

        [Fact]
        public void ComplexTypeConverter_UsesDeserializerToDeserializeComplexTypes()
        {
            var deserializer = new StaticDeserializerBuilder(new StaticContext()).WithTypeConverter(new ComplexTypeConverter()).Build();
            var yaml = @"inner.prop1: prop1
inner.prop2: prop2
prop2:
  Prop1: 2.1
  Prop2: 2.2";
            var actual = deserializer.Deserialize<ComplexType>(yaml);
            Assert.Equal("prop1", actual.InnerType1.Prop1);
            Assert.Equal("prop2", actual.InnerType1.Prop2);
            Assert.Equal("2.1", actual.InnerType2.Prop1);
            Assert.Equal("2.2", actual.InnerType2.Prop2);
        }

        [YamlSerializable]
        public class ComplexType
        {
            public InnerType InnerType1 { get; set; }
            public InnerType InnerType2 { get; set; }
        }

        [YamlSerializable]
        public class InnerType
        {
            public string Prop1 { get; set; }
            public string Prop2 { get; set; }
        }

        private class ComplexTypeConverter : IYamlTypeConverter
        {
            public bool Accepts(Type type)
            {
                if (type == typeof(ComplexType))
                {
                    return true;
                }
                return false;
            }

            public object ReadYaml(IParser parser, Type type, ObjectDeserializer rootDeserializer)
            {
                parser.Consume<MappingStart>();

                var result = new ComplexType();
                result.InnerType1 = new InnerType();

                Consume(parser, result, rootDeserializer);
                Consume(parser, result, rootDeserializer);
                Consume(parser, result, rootDeserializer);

                parser.Consume<MappingEnd>();

                return result;
            }

            public void WriteYaml(IEmitter emitter, object value, Type type, ObjectSerializer serializer)
            {
                var c = (ComplexType)value;
                emitter.Emit(new MappingStart());
                emitter.Emit(new Scalar("inner.prop1"));
                emitter.Emit(new Scalar(c.InnerType1.Prop1));
                emitter.Emit(new Scalar("inner.prop2"));
                emitter.Emit(new Scalar(c.InnerType1.Prop2));
                emitter.Emit(new Scalar("prop2"));
                serializer(c.InnerType2);
                emitter.Emit(new MappingEnd());
            }

            private void Consume(IParser parser, ComplexType type, ObjectDeserializer deserializer)
            {
                var name = parser.Consume<Scalar>();
                if (name.Value == "inner.prop1")
                {
                    var value = parser.Consume<Scalar>();
                    type.InnerType1.Prop1 = value.Value;
                }
                else if (name.Value == "inner.prop2")
                {
                    var value = parser.Consume<Scalar>();
                    type.InnerType1.Prop2 = value.Value;
                }
                else if (name.Value == "prop2")
                {
                    var value = deserializer(typeof(InnerType));
                    type.InnerType2 = (InnerType)value;
                }
                else
                {
                    throw new Exception("Invalid property name");
                }
            }
        }

        private void ExecuteListOverrideTest<TClass>() where TClass : InterfaceLists
        {
            var yaml = @"Test:
- value1
- value2
";
            var deserializer = new StaticDeserializerBuilder(new StaticContext()).Build();
            var actual = deserializer.Deserialize<TClass>(yaml);
            Assert.NotNull(actual);
            Assert.IsType<List<string>>(actual.TestValue);
            Assert.Equal("value1", ((List<string>)actual.TestValue)[0]);
            Assert.Equal("value2", ((List<string>)actual.TestValue)[1]);
        }

        [Fact]
        public void UnregisteredTypeThrowsDescriptiveException()
        {
            var context = new StaticContext();
            var factory = context.GetFactory();
            var ex = Assert.Throws<InvalidOperationException>(() => factory.Create(typeof(UnregisteredType)));
            Assert.Contains("is not registered in the YamlDotNet static context", ex.Message);
            Assert.Contains("YamlSerializable", ex.Message);
        }

        [YamlSerializable]
        public class TestState
        {
            public int OnDeserializedCallCount { get; set; }
            public int OnDeserializingCallCount { get; set; }
            public int OnSerializedCallCount { get; set; }
            public int OnSerializingCallCount { get; set; }

            public string Test { get; set; } = string.Empty;

            [OnDeserialized]
            public void Deserialized() => OnDeserializedCallCount++;

            [OnDeserializing]
            public void Deserializing() => OnDeserializingCallCount++;

            [OnSerialized]
            public void Serialized() => OnSerializedCallCount++;

            [OnSerializing]
            public void Serializing() => OnSerializingCallCount++;
        }

    }
    public class InheritedClass
    {
        public string Inherited { get; set; }
    }

    [YamlSerializable]
    public class SerializedInheritedClass : InheritedClass
    {
        public string NotInherited { get; set; }
    }

    [YamlSerializable]
    public class RegularObjectOuter
    {
        public string Prop1 { get; set; }
        public int Prop2 { get; set; }
        [YamlMember(Alias = "Hello", Description = "A Description", ScalarStyle = YamlDotNet.Core.ScalarStyle.DoubleQuoted)]
        public string Member { get; set; }
        [YamlIgnore]
        public string Ignored { get; set; } = "I am ignored";
        public RegularObjectInner Inner { get; set; }
        public NestedClass Nested { get; set; }

        public Dictionary<string, string[]> DictionaryOfArrays { get; set; }

        public object SomeValue { get; set; }

        public object SomeDictionary { get; set; }

        [YamlSerializable]
        public class NestedClass
        {
            public string NestedProp { get; set; }
        }
    }

    [YamlSerializable]
    public class RegularObjectInner
    {
        public string Prop1 { get; set; }
        public int Prop2 { get; set; }
    }

    [YamlSerializable]
    public class EnumerableClass : InterfaceLists<IEnumerable<string>>
    {
        public IEnumerable<string> Test { get; set; }
        public object TestValue => Test;
    }

    [YamlSerializable]
    public class CollectionClass : InterfaceLists<ICollection<string>>
    {
        public ICollection<string> Test { get; set; }
        public object TestValue => Test;
    }

    [YamlSerializable]
    public class ListClass : InterfaceLists<IList<string>>
    {
        public IList<string> Test { get; set; }
        public object TestValue => Test;
    }

    [YamlSerializable]
    public class ReadOnlyCollectionClass : InterfaceLists<IReadOnlyCollection<string>>
    {
        public IReadOnlyCollection<string> Test { get; set; }
        public object TestValue => Test;
    }

    [YamlSerializable]
    public class ReadOnlyListClass : InterfaceLists<IReadOnlyList<string>>
    {
        public IReadOnlyList<string> Test { get; set; }
        public object TestValue => Test;
    }

    [YamlSerializable]
    public class ReadOnlyDictionaryClass
    {
        public IReadOnlyDictionary<string, string> Test { get; set; }
    }

    [YamlSerializable]
    public class InterfaceDictionaryClass
    {
        public IDictionary<string, string> Test { get; set; }
        public IDictionary<int, IDictionary<string, string>> Nested { get; set; }
    }

    public class GenericOnlyDictionary<TKey, TValue> : IDictionary<TKey, TValue>
    {
        private readonly Dictionary<TKey, TValue> inner = new Dictionary<TKey, TValue>();

        public TValue this[TKey key] { get => inner[key]; set => inner[key] = value; }
        public ICollection<TKey> Keys => inner.Keys;
        public ICollection<TValue> Values => inner.Values;
        public int Count => inner.Count;
        public bool IsReadOnly => false;
        public void Add(TKey key, TValue value) => inner.Add(key, value);
        public void Add(KeyValuePair<TKey, TValue> item) => ((ICollection<KeyValuePair<TKey, TValue>>)inner).Add(item);
        public void Clear() => inner.Clear();
        public bool Contains(KeyValuePair<TKey, TValue> item) => ((ICollection<KeyValuePair<TKey, TValue>>)inner).Contains(item);
        public bool ContainsKey(TKey key) => inner.ContainsKey(key);
        public void CopyTo(KeyValuePair<TKey, TValue>[] array, int index) => ((ICollection<KeyValuePair<TKey, TValue>>)inner).CopyTo(array, index);
        public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => inner.GetEnumerator();
        public bool Remove(TKey key) => inner.Remove(key);
        public bool Remove(KeyValuePair<TKey, TValue> item) => ((ICollection<KeyValuePair<TKey, TValue>>)inner).Remove(item);
        public bool TryGetValue(TKey key, out TValue value) => inner.TryGetValue(key, out value);
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [YamlSerializable]
    public class AttributedConverterClass
    {
        [YamlConverter(typeof(PrefixConverter<int>))]
        [YamlMember(Alias = "alias", Description = "A description")]
        public string Value { get; set; }

        [YamlConverter(typeof(PrefixConverter<int>))]
        public string Field;
    }

    public class PrefixConverter<T> : IYamlTypeConverter
    {
        public bool Accepts(Type type) => false;

        public object ReadYaml(IParser parser, Type type, ObjectDeserializer rootDeserializer)
        {
            return parser.Consume<Scalar>().Value.Substring("converted-".Length);
        }

        public void WriteYaml(IEmitter emitter, object value, Type type, ObjectSerializer serializer)
        {
            emitter.Emit(new Scalar("converted-" + value));
        }
    }

    public interface InterfaceLists<TType> : InterfaceLists where TType : IEnumerable
    {
        TType Test { get; set; }
    }

    public interface InterfaceLists
    {
        object TestValue { get; }
    }

    // Not decorated with [YamlSerializable] — intentionally unregistered
    public class UnregisteredType
    {
        public string Value { get; set; }
    }

#if NET8_0_OR_GREATER
    [YamlSerializable]
    public class InitOnlyClass
    {
        public string Value { get; init; } = "initial";
        public string Writable { get; set; }
    }

    [YamlSerializable]
    public struct InitOnlyStruct
    {
        public string Value { get; init; }
    }

    [YamlSerializable]
    public class RequiredInitOnlyClass
    {
        public required string Value { get; init; }
    }

    [YamlSerializable]
    public class RequiredMemberClass
    {
        public required string Name { get; set; }
        public required int Value { get; set; }
    }
#endif
    public class GenericOuter<TOuter>
    {
        public class Middle<TMiddle>
        {
            public class Inner<TInner>
            {
                public TOuter OuterValue { get; set; }
                public TMiddle MiddleValue { get; set; }
                public TInner InnerValue { get; set; }
            }
        }
    }

    public class GenericHolder<T>
    {
        public T Value { get; set; }
    }

    public class GenericEmpty<T>
    {
        public string Name { get; set; }
    }

    public static class FixtureModels
    {
        public static class ConfigurationAndAttributes
        {
            [YamlSerializable]
            public sealed class PropertyNameModel
            {
                public string Name { get; set; } = "name";
                public ConfigurationKind Kind { get; set; }
                public List<ConfigurationKind> Kinds { get; set; } = new List<ConfigurationKind>();

                [YamlSerializable]
                public enum ConfigurationKind
                {
                    First,
                    Second
                }
            }
        }
    }
}
