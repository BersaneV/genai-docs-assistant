using System.Reflection;
using System.Xml.Linq;
using GenAiDocsAssistant.Api;
using GenAiDocsAssistant.Application.UseCases;
using GenAiDocsAssistant.Domain;
using GenAiDocsAssistant.Infrastructure.Persistence;

namespace GenAiDocsAssistant.Architecture.Tests;

/// <summary>
/// Guards the clean-architecture dependency rule: Domain <- Application <- Infrastructure <- Api.
/// Project references and packages are read from the .csproj files (what the build actually uses) and
/// cross-checked against the references compiled into each assembly.
///
/// Negative control: add &lt;PackageReference Include="Microsoft.Data.Sqlite" Version="8.0.34" /&gt; to
/// GenAiDocsAssistant.Domain.csproj. Project cycles are rejected by the compiler on their own, so the
/// violations that can actually slip in are packages, framework references and references that skip a layer;
/// this test must then fail (see docs/EVALUATION.md for the recorded run).
/// </summary>
public class ArchitectureTests
{
    private const string Prefix = "GenAiDocsAssistant.";

    private static readonly string Root = FindRoot();

    public static TheoryData<string, string[], string[]> Layers() => new()
    {
        // layer, allowed project references, allowed package references
        { "Domain", [], [] },
        { "Application", ["Domain"], ["Microsoft.Extensions.Logging.Abstractions"] },
        { "Infrastructure", ["Application", "Domain"], ["Microsoft.Data.Sqlite"] },
        { "Api", ["Application", "Domain", "Infrastructure"], ["Swashbuckle.AspNetCore"] },
    };

    [Theory]
    [MemberData(nameof(Layers))]
    public void Project_references_and_packages_follow_the_dependency_rule(string layer, string[] allowedProjects, string[] allowedPackages)
    {
        var project = Csproj(layer);

        var projects = project.Descendants("ProjectReference")
            .Select(e => Path.GetFileNameWithoutExtension(((string)e.Attribute("Include")!).Replace('\\', '/')).Replace(Prefix, string.Empty))
            .Order().ToArray();
        var packages = project.Descendants("PackageReference").Select(e => (string)e.Attribute("Include")!).Order().ToArray();

        Assert.Equal(allowedProjects.Order(), projects);
        Assert.Equal(allowedPackages.Order(), packages);
    }

    [Theory]
    [InlineData("Domain")]
    [InlineData("Application")]
    [InlineData("Infrastructure")]
    public void Inner_layers_do_not_use_the_web_framework(string layer)
    {
        Assert.Empty(Csproj(layer).Descendants("FrameworkReference"));
        Assert.Equal("Microsoft.NET.Sdk", (string?)Csproj(layer).Root!.Attribute("Sdk"));
    }

    [Fact]
    public void Compiled_domain_assembly_references_no_other_layer_and_no_infrastructure_library()
    {
        var references = ReferencedNames(typeof(DocumentLimits).Assembly);

        Assert.DoesNotContain(references, r => r.StartsWith(Prefix, StringComparison.Ordinal));
        AssertNoExternalLibraries(references);
    }

    [Fact]
    public void Compiled_application_assembly_references_only_the_domain()
    {
        var references = ReferencedNames(typeof(AskQuestionUseCase).Assembly);

        Assert.Equal([Prefix + "Domain"], references.Where(r => r.StartsWith(Prefix, StringComparison.Ordinal)));
        AssertNoExternalLibraries(references);
    }

    [Fact]
    public void Domain_and_application_sources_know_nothing_about_http_or_the_ollama_provider()
    {
        foreach (var layer in new[] { "Domain", "Application" })
        {
            var offenders = Directory.EnumerateFiles(Path.Combine(Root, "src", $"{Prefix}{layer}"), "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
                .Where(f => File.ReadAllText(f).Contains("System.Net.Http", StringComparison.Ordinal)
                         || File.ReadAllText(f).Contains("HttpClient", StringComparison.Ordinal)
                         || File.ReadAllText(f).Contains("Ollama", StringComparison.OrdinalIgnoreCase)
                         || File.ReadAllText(f).Contains($"{Prefix}Infrastructure", StringComparison.Ordinal));
            Assert.Empty(offenders);
        }
    }

    [Fact]
    public void Compiled_infrastructure_assembly_never_references_the_api()
    {
        var references = ReferencedNames(typeof(SqliteStore).Assembly);

        Assert.DoesNotContain(Prefix + "Api", references);
        Assert.DoesNotContain(references, r => r.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }

    [Fact]
    public void Api_contracts_do_not_leak_domain_or_application_types()
    {
        var contracts = typeof(CompositionRoot).Assembly.GetTypes()
            .Where(t => t.Namespace == "GenAiDocsAssistant.Api.Contracts")
            .ToList();

        Assert.NotEmpty(contracts);
        foreach (var type in contracts)
        {
            foreach (var property in type.GetProperties())
            {
                var offenders = Flatten(property.PropertyType)
                    .Where(t => t.Namespace?.StartsWith(Prefix + "Domain", StringComparison.Ordinal) == true
                             || t.Namespace?.StartsWith(Prefix + "Application", StringComparison.Ordinal) == true);
                Assert.Empty(offenders);
            }
        }
    }

    private static IEnumerable<Type> Flatten(Type type) =>
        type.IsGenericType ? type.GetGenericArguments().SelectMany(Flatten).Append(type) : [type];

    private static string[] ReferencedNames(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!).ToArray();

    private static void AssertNoExternalLibraries(string[] references)
    {
        string[] forbidden = ["Microsoft.Data.Sqlite", "SQLitePCLRaw", "System.Net.Http", "Microsoft.Extensions.Http", "Microsoft.AspNetCore", "System.Data"];
        Assert.DoesNotContain(references, r => forbidden.Any(f => r.StartsWith(f, StringComparison.Ordinal)));
    }

    private static XDocument Csproj(string layer) =>
        XDocument.Load(Path.Combine(Root, "src", $"{Prefix}{layer}", $"{Prefix}{layer}.csproj"));

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "GenAiDocsAssistant.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root (GenAiDocsAssistant.sln) not found.");
    }
}
