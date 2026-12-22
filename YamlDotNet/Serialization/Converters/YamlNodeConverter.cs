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
using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.Helpers;
using YamlDotNet.RepresentationModel;
using YamlDotNet.Serialization.Schemas;

namespace YamlDotNet.Serialization.Converters
{
    /// <summary>
    /// Serializes <see cref="YamlNode"/>, <see cref="YamlDocument"/> and <see cref="YamlStream"/> instances
    /// as values that are compatible with JSON.
    /// </summary>
    public sealed class YamlNodeConverter : IYamlTypeConverter
    {
        private static readonly Regex IntegerRegex = new Regex(@"^[-+]?[0-9][0-9_]*$", StandardRegexOptions.Compiled);
        private static readonly Regex HexIntegerRegex = new Regex(@"^[-+]?0x[0-9a-fA-F_]+$", StandardRegexOptions.Compiled);
        private static readonly Regex OctalIntegerRegex = new Regex(@"^[-+]?0o[0-7_]+$", StandardRegexOptions.Compiled);
        private static readonly Regex FloatRegex = new Regex(@"^[-+]?(\.[0-9][0-9_]*|[0-9][0-9_]*(\.[0-9_]*)?)([eE][-+]?[0-9]+)?$", StandardRegexOptions.Compiled);
        private static readonly Regex BooleanTrueRegex = new Regex("^(true|y|yes|on)$", RegexOptions.IgnoreCase | StandardRegexOptions.Compiled);
        private static readonly Regex BooleanFalseRegex = new Regex("^(false|n|no|off)$", RegexOptions.IgnoreCase | StandardRegexOptions.Compiled);

        public bool Accepts(Type type)
        {
            return typeof(YamlNode).IsAssignableFrom(type)
                || typeof(YamlDocument).IsAssignableFrom(type)
                || typeof(YamlStream).IsAssignableFrom(type);
        }

        public object? ReadYaml(IParser parser, Type type, ObjectDeserializer rootDeserializer)
        {
            throw new NotSupportedException("Deserialization of YAML representation model types is not supported.");
        }

        public void WriteYaml(IEmitter emitter, object? value, Type type, ObjectSerializer serializer)
        {
            serializer(ConvertToSerializableValue(value), null);
        }

        private static object? ConvertToSerializableValue(object? value)
        {
            switch (value)
            {
                case null:
                    return null;
                case YamlDocument document:
                    return ConvertToSerializableValue(document.RootNode);
                case YamlStream stream:
                    var documents = new List<object?>();
                    foreach (var document in stream.Documents)
                    {
                        documents.Add(ConvertToSerializableValue(document.RootNode));
                    }
                    return documents;
                case YamlNode node:
                    return ConvertNode(node);
                default:
                    return value;
            }
        }

        private static object? ConvertNode(YamlNode node)
        {
            switch (node)
            {
                case YamlScalarNode scalar:
                    return ConvertScalar(scalar);
                case YamlSequenceNode sequence:
                    var items = new List<object?>();
                    foreach (var child in sequence.Children)
                    {
                        items.Add(ConvertNode(child));
                    }
                    return items;
                case YamlMappingNode mapping:
                    var entries = new Dictionary<string, object?>();
                    foreach (var entry in mapping.Children)
                    {
                        entries[ConvertKey(entry.Key)] = ConvertNode(entry.Value);
                    }
                    return entries;
                default:
                    throw new NotSupportedException($"Cannot serialize a '{node.NodeType}' node as JSON.");
            }
        }

        private static string ConvertKey(YamlNode key)
        {
            return key is YamlScalarNode scalar
                ? scalar.Value ?? string.Empty
                : key.ToString() ?? string.Empty;
        }

        private static object? ConvertScalar(YamlScalarNode scalar)
        {
            var value = scalar.Value;
            if (value == null)
            {
                return null;
            }

            var tag = scalar.Tag;
            if (tag == JsonSchema.Tags.Null)
            {
                return null;
            }
            if (tag == FailsafeSchema.Tags.Str)
            {
                return value;
            }
            if (tag == JsonSchema.Tags.Bool)
            {
                return (object?)ParseBoolean(value) ?? value;
            }
            if (tag == JsonSchema.Tags.Int)
            {
                return ParseInteger(value) ?? (object?)ParseFloat(value) ?? value;
            }
            if (tag == JsonSchema.Tags.Float)
            {
                return (object?)ParseFloat(value) ?? ParseInteger(value) ?? value;
            }
            if (!tag.IsEmpty && !tag.IsNonSpecific)
            {
                return value;
            }

            if (scalar.Style != ScalarStyle.Plain && scalar.Style != ScalarStyle.Any)
            {
                return value;
            }

            if (scalar.Style == ScalarStyle.Plain && value.Length == 0)
            {
                return null;
            }

            switch (value)
            {
                case "~":
                case "null":
                case "Null":
                case "NULL":
                    return null;
                case "true":
                case "True":
                case "TRUE":
                    return true;
                case "false":
                case "False":
                case "FALSE":
                    return false;
            }

            if (IntegerRegex.IsMatch(value) || HexIntegerRegex.IsMatch(value) || OctalIntegerRegex.IsMatch(value))
            {
                return ParseInteger(value) ?? (object)value;
            }

            if (FloatRegex.IsMatch(value))
            {
                return ParseFloat(value) ?? (object)value;
            }

            return value;
        }

        private static bool? ParseBoolean(string value)
        {
            if (BooleanTrueRegex.IsMatch(value))
            {
                return true;
            }
            if (BooleanFalseRegex.IsMatch(value))
            {
                return false;
            }
            return null;
        }

        private static object? ParseInteger(string value)
        {
            var normalized = value.Replace("_", string.Empty);
            var negative = false;
            if (normalized.Length > 0 && normalized[0] == '+')
            {
                normalized = normalized.Substring(1);
            }
            else if (normalized.Length > 0 && normalized[0] == '-')
            {
                negative = true;
                normalized = normalized.Substring(1);
            }

            if (normalized.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                return ParseRadix(normalized.Substring(2), 16, negative);
            }

            if (normalized.StartsWith("0o", StringComparison.OrdinalIgnoreCase))
            {
                return ParseRadix(normalized.Substring(2), 8, negative);
            }

            if (long.TryParse(value.Replace("_", string.Empty), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var signed))
            {
                return signed;
            }
            if (ulong.TryParse(value.Replace("_", string.Empty), NumberStyles.None, CultureInfo.InvariantCulture, out var unsigned))
            {
                return unsigned;
            }
            return null;
        }

        private static object? ParseRadix(string digits, int radix, bool negative)
        {
            ulong result = 0;
            if (digits.Length == 0)
            {
                return null;
            }
            foreach (var digit in digits)
            {
                int digitValue;
                if (digit >= '0' && digit <= '9')
                {
                    digitValue = digit - '0';
                }
                else if (digit >= 'a' && digit <= 'f')
                {
                    digitValue = digit - 'a' + 10;
                }
                else if (digit >= 'A' && digit <= 'F')
                {
                    digitValue = digit - 'A' + 10;
                }
                else
                {
                    return null;
                }

                if (digitValue >= radix || result > (ulong.MaxValue - (ulong)digitValue) / (ulong)radix)
                {
                    return null;
                }
                result = result * (ulong)radix + (ulong)digitValue;
            }

            if (!negative)
            {
                return result <= long.MaxValue ? (object)(long)result : result;
            }
            if (result == 9223372036854775808UL)
            {
                return long.MinValue;
            }
            return result < 9223372036854775808UL ? (object)(-(long)result) : null;
        }

        private static double? ParseFloat(string value)
        {
            var normalized = value.Replace("_", string.Empty);
            if (double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
            {
                return result;
            }
            return null;
        }
    }
}
