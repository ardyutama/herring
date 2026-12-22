using System.Reflection;
using System.Text.RegularExpressions;
using FluentValidation;
using Herring.Application.Abstractions.Data;
using Herring.Application.Abstractions.Messaging;
using Herring.Domain;
using Herring.Infrastructure;
using NetArchTest.Rules;
using Xunit;

namespace Herring.Tests.Architecture;

public sealed partial class SliceArchitectureTests
{
    private const string ApplicationNamespace = "Herring.Application";
    private const string InfrastructureNamespace = "Herring.Infrastructure";
    private const string ApiNamespace = "Herring.Web.Api";
    private static readonly Assembly DomainAssembly = typeof(Entity).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(IApplicationDbContext).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(AppDbContext).Assembly;

    [GeneratedRegex(@"\bEnum\.(?:Try)?Parse\b", RegexOptions.CultureInvariant)]
    private static partial Regex RawEnumParsePattern();

    [Fact]
    public void Domain_does_not_depend_on_outer_layers()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                ApplicationNamespace,
                InfrastructureNamespace,
                ApiNamespace,
                "Microsoft.EntityFrameworkCore")
            .GetResult();

        Assert.True(result.IsSuccessful, FailingTypes(result));
    }

    [Fact]
    public void Application_does_not_depend_on_infrastructure_or_api()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                InfrastructureNamespace,
                ApiNamespace,
                "Microsoft.AspNetCore")
            .GetResult();

        Assert.True(result.IsSuccessful, FailingTypes(result));
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_api()
    {
        var result = Types.InAssembly(InfrastructureAssembly)
            .ShouldNot()
            .HaveDependencyOn(ApiNamespace)
            .GetResult();

        Assert.True(result.IsSuccessful, FailingTypes(result));
    }

    [Fact]
    public void Application_feature_slices_do_not_depend_on_each_other()
    {
        var features = FeatureNames();
        Assert.NotEmpty(features);
        var failures = new List<string>();

        foreach (var feature in features)
        {
            var otherSlices = features
                .Where(other => other != feature)
                .Select(other => $"{ApplicationNamespace}.Features.{other}")
                .ToArray();

            var result = Types.InAssembly(ApplicationAssembly)
                .That().ResideInNamespaceMatching($@"^{ApplicationNamespace}\.Features\.{feature}(\.|$)")
                .ShouldNot().HaveDependencyOnAny(otherSlices)
                .GetResult();

            if (!result.IsSuccessful)
            {
                failures.Add($"{feature}: {FailingTypes(result)}");
            }
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Fact]
    public void Application_and_Api_use_EnumParsing_instead_of_raw_Enum_Parse()
    {
        var repoRoot = FindRepoRoot();
        var violations = new List<string>();

        foreach (var project in new[] { "src/Herring.Application", "src/Herring.Web.Api" })
        {
            var projectDir = Path.Combine(repoRoot, project);
            foreach (var file in SourceFilesUnder(projectDir))
            {
                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                {
                    if (RawEnumParsePattern().IsMatch(lines[i]))
                    {
                        var relativePath = Path.GetRelativePath(repoRoot, file);
                        violations.Add($"{relativePath}:{i + 1}");
                    }
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            $"Use Herring.Domain.EnumParsing.TryParseDefined<TEnum> instead of raw Enum.Parse/TryParse (CONTEXT.md: Enum Parsing). Found: {string.Join(", ", violations)}");
    }

    [Fact]
    public void Every_command_has_a_FluentValidation_validator()
    {
        var validatedTypes = ApplicationAssembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .SelectMany(type => type.GetInterfaces())
            .Where(iface => iface.IsGenericType && iface.GetGenericTypeDefinition() == typeof(IValidator<>))
            .Select(iface => iface.GetGenericArguments()[0])
            .ToHashSet();

        var missing = ApplicationAssembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(ICommand).IsAssignableFrom(type))
            .Where(commandType => !validatedTypes.Contains(commandType))
            .Select(type => type.FullName ?? type.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.True(
            missing.Length == 0,
            $"Every ICommand must have a sibling FluentValidation AbstractValidator<TCommand> so ValidationDecorator runs before the handler (docs/agents/dotnet.md). Missing: {string.Join(", ", missing)}");
    }

    [Fact]
    public void Domain_entities_and_application_handlers_are_sealed()
    {
        var unsealedEntities = DomainAssembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(Entity).IsAssignableFrom(type))
            .Where(type => !type.IsSealed)
            .Select(type => type.FullName ?? type.Name);

        var handlerDefinitions = new HashSet<Type>
        {
            typeof(ICommandHandler<>),
            typeof(ICommandHandler<,>),
            typeof(IQueryHandler<,>)
        };

        var badHandlers = ApplicationAssembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .Where(type => type.GetInterfaces().Any(iface =>
                iface.IsGenericType && handlerDefinitions.Contains(iface.GetGenericTypeDefinition())))
            .Where(type => !type.IsSealed || type.IsPublic)
            .Select(type => type.FullName ?? type.Name);

        var violations = unsealedEntities.Concat(badHandlers).OrderBy(name => name, StringComparer.Ordinal).ToArray();

        Assert.True(
            violations.Length == 0,
            $"Domain entities must be sealed and Application handlers must be internal sealed (docs/agents/dotnet.md). Found: {string.Join(", ", violations)}");
    }

    [Fact]
    public void Every_endpoint_declares_WithTags_and_WithName()
    {
        var repoRoot = FindRepoRoot();
        var endpointsDir = Path.Combine(repoRoot, "src/Herring.Web.Api/Endpoints");
        var violations = new List<string>();

        foreach (var file in SourceFilesUnder(endpointsDir))
        {
            var text = File.ReadAllText(file);
            if (!text.Contains(": IEndpoint", StringComparison.Ordinal))
            {
                continue;
            }

            var hasTags = text.Contains(".WithTags(", StringComparison.Ordinal);
            var hasName = text.Contains(".WithName(", StringComparison.Ordinal);
            if (!hasTags || !hasName)
            {
                var relativePath = Path.GetRelativePath(repoRoot, file);
                violations.Add($"{relativePath} (WithTags={hasTags}, WithName={hasName})");
            }
        }

        Assert.True(
            violations.Count == 0,
            $"Every IEndpoint must call both WithTags(...) and WithName(...) for OpenAPI/Scalar metadata (docs/agents/dotnet.md). Violations: {string.Join(", ", violations)}");
    }

    [Fact]
    public void Scratch_contains_no_committed_handoff_files()
    {
        var repoRoot = FindRepoRoot();
        var scratchDir = Path.Combine(repoRoot, ".scratch");
        if (!Directory.Exists(scratchDir))
        {
            return;
        }

        var handoffs = Directory.EnumerateFiles(scratchDir, "*handoff*.md", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(repoRoot, file))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();

        Assert.True(
            handoffs.Length == 0,
            $"Throwaway handoff files must not live under .scratch/ (docs/agents/issue-tracker.md). Remove: {string.Join(", ", handoffs)}");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Herring.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate repository root containing Herring.slnx.");
    }

    private static IEnumerable<string> SourceFilesUnder(string root) =>
        Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(path =>
                !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal) &&
                !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    private static string[] FeatureNames() =>
        ApplicationAssembly.GetTypes()
            .Select(type => type.Namespace)
            .Where(ns => ns is not null && ns.StartsWith($"{ApplicationNamespace}.Features.", StringComparison.Ordinal))
            .Select(ns => ns![$"{ApplicationNamespace}.Features.".Length..].Split('.')[0])
            .Where(segment => segment != "Shared")
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    private static string FailingTypes(TestResult result) =>
        string.Join(", ", result.FailingTypeNames ?? []);
}
