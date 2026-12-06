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
using System.Reflection;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace YamlDotNet.Test.Analyzers.StaticGenerator
{
    /// <summary>
    /// Inspects the source that the static generator emits. Some of its output is only valid or
    /// only silent when the generator itself got it right: an indexer used to be emitted as a
    /// property named <c>this[]</c>, which is not valid C#, and an init-only property used to be
    /// emitted as a setter, which fails with CS8852. Both are reported on generated trees only,
    /// so they cannot be covered by the runtime tests in this folder.
    /// </summary>
    public class StaticGeneratorSourceTests
    {
        private const string ProbeNamespace = "SourceProbe";

        private const string ProbeSource = $$"""
        using YamlDotNet.Serialization;

        // net4.7 lacks this type; declaring it keeps the probe source identical for every target.
        namespace System.Runtime.CompilerServices
        {
            internal sealed class IsExternalInit { }
        }

        namespace {{ProbeNamespace}}
        {
            public class ProbeDto
            {
                public string Name { get; set; }
                public string ReadOnly { get; }
                public string InitOnly { get; init; } = ""init"";
                public string this[string key]
                {
                    get { return null; }
                    set { }
                }
            }

            [YamlStaticContext]
            [YamlSerializable(typeof(ProbeDto))]
            public partial class ProbeContext : StaticContext
            {
            }
        }
        """;

        private static readonly CSharpParseOptions ParseOptions = new(documentationMode: DocumentationMode.Diagnose);

        private static readonly IReadOnlyList<MetadataReference> References = [.. AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location))
            .Select(a => (MetadataReference)MetadataReference.CreateFromFile(a.Location))];

        [Fact]
        public void GeneratedSourceForTypeWithIndexerAndInitOnlyPropertyCompiles()
        {
            var result = Generate(ProbeSource);

            result.Diagnostics
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .Should().BeEmpty("the generated source must compile");

            result.Diagnostics
                .Where(d => d.Severity >= DiagnosticSeverity.Warning && d.Location.SourceTree == result.GeneratedTree)
                .Should().BeEmpty("the generated source must not produce warnings");

            result.GeneratedText.Should().NotContain("this[]", "indexers are not addressable through IObjectAccessor");
            result.GeneratedText.Should().NotContain("v.this", "an indexer assignment would not be valid C#");
        }

        [Fact]
        public void GeneratedSourceKeepsTheNonIndexerProperties()
        {
            var result = Generate(ProbeSource);

            result.GeneratedText.Should().Contain("\"Name\", true", "a read/write property stays writable");
            result.GeneratedText.Should().Contain("case \"Name\": v.Name = (System.String)value; return;");
            result.GeneratedText.Should().Contain("\"ReadOnly\", false", "a get-only property is read-only");
            result.GeneratedText.Should().NotContain("case \"ReadOnly\": v.ReadOnly", "a get-only property has no setter");
            result.GeneratedText.Should().Contain("case \"ReadOnly\": return v.ReadOnly;");
        }

        [Fact]
        public void GeneratedSourceTreatsInitOnlyPropertyAsReadOnly()
        {
            var result = Generate(ProbeSource);

            result.GeneratedText.Should().Contain("\"InitOnly\", false", "init-only properties cannot be assigned through IObjectAccessor");
            result.GeneratedText.Should().NotContain("case \"InitOnly\": v.InitOnly", "assigning an init-only property outside an initializer does not compile");
            result.GeneratedText.Should().Contain("case \"InitOnly\": return v.InitOnly;");
        }

        [Fact]
        public void GeneratedSourceStartsWithAutoGeneratedHeader()
        {
            var result = Generate(ProbeSource);

            result.GeneratedText.Split(["\r\n", "\n"], StringSplitOptions.None)
                .Take(5)
                .Should().Equal(
                    "// <auto-generated>",
                    "//     This code was generated by YamlDotNet.Analyzers.StaticGenerator.",
                    "// </auto-generated>",
                    string.Empty,
                    "#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member");
        }

        [Fact]
        public void GeneratedSourceSuppressesMissingXmlCommentWarnings()
        {
            var result = Generate(ProbeSource);

            result.Diagnostics
                .Where(d => d.Id == "CS1591" && d.Location.SourceTree == result.GeneratedTree)
                .Should().BeEmpty("the generated file disables CS1591 for its public members");

            // The auto-generated comment alone does not suppress CS1591, so removing the pragma must
            // bring the warnings back. This keeps the pragma from being dropped as redundant.
            var sourceWithoutPragma = string.Join(
                "\n",
                result.GeneratedText
                    .Split(["\r\n", "\n"], StringSplitOptions.None)
                    .Where(line => !line.StartsWith("#pragma warning disable CS1591", StringComparison.Ordinal)));

            var strippedTree = CSharpSyntaxTree.ParseText(sourceWithoutPragma, ParseOptions);
            var strippedCompilation = CSharpCompilation.Create(
                "SourceProbeWithoutPragma",
                [CSharpSyntaxTree.ParseText(ProbeSource, ParseOptions), strippedTree],
                References,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            strippedCompilation.GetDiagnostics()
                .Where(d => d.Id == "CS1591" && d.Location.SourceTree == strippedTree)
                .Should().NotBeEmpty("CS1591 is suppressed by the pragma, not by the auto-generated comment");
        }

        private static GenerationResult Generate(string source)
        {
            var compilation = CSharpCompilation.Create(
                "SourceProbe",
                [CSharpSyntaxTree.ParseText(source, ParseOptions)],
                References,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            var driver = CSharpGeneratorDriver.Create([CreateGenerator()], parseOptions: ParseOptions)
                .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var driverDiagnostics);

            var generatedTrees = driver.GetRunResult().GeneratedTrees;
            generatedTrees.Should().ContainSingle("the generator must have produced the context");
            driverDiagnostics.Should().BeEmpty("the generator must not report diagnostics");

            return new GenerationResult(
                output.GetDiagnostics(),
                generatedTrees.Single(),
                generatedTrees.Single().GetText().ToString());
        }

        // The generator assembly is not strong named, so the signed test assembly cannot reference it at
        // compile time. The build copies it to generator/ and it is loaded from there.
        private static ISourceGenerator CreateGenerator()
        {
            var path = Path.Combine(AppContext.BaseDirectory, "generator", "YamlDotNet.Analyzers.StaticGenerator.dll");
            var type = Assembly.LoadFrom(path).GetType("YamlDotNet.Analyzers.StaticGenerator.TypeFactoryGenerator", throwOnError: true)!;
            return (ISourceGenerator)Activator.CreateInstance(type)!;
        }

        private sealed class GenerationResult(IReadOnlyList<Diagnostic> diagnostics, SyntaxTree generatedTree, string generatedText)
        {
            public IReadOnlyList<Diagnostic> Diagnostics { get; } = diagnostics;

            public SyntaxTree GeneratedTree { get; } = generatedTree;

            public string GeneratedText { get; } = generatedText;
        }
    }
}
