using System.Reflection;
using ArchitectureGuardrails.Tests.Fixtures;
using SampleApp.Domain;

namespace ArchitectureGuardrails.Tests;

public sealed class ArchitectureInventoryTests(ITestOutputHelper output)
{
    [Fact]
    public async Task RepositoryProjectsHaveAnArchitectureTestInventory()
    {
        var assembly = typeof(ArchitectureInventoryTests).Assembly;
        var cancellationToken = TestContext.Current.CancellationToken;
        var root = ProjectDiscovery.FindRepositoryRoot(AppContext.BaseDirectory, "ArchitectureGuardrails.slnx", "global.json");
        var framework = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "InventoryTargetFramework").Value!;
        var options = ProjectDiscoveryOptions.ForAssembly(assembly) with
        {
            Properties = new Dictionary<string, string>(StringComparer.Ordinal) { ["ValidationTargetFramework"] = framework }
        };
        var projects = await ProjectDiscovery.DiscoverAsync(root, options, cancellationToken);

        var report = ArchitectureInventory.CreateReport(projects, assembly.GetTypes(), IsXunitTest);
        output.WriteLine(report.ToString());
        foreach (var entry in report.Uncovered)
        {
            TestContext.Current.AddWarning(entry.ToString());
        }

        await File.WriteAllTextAsync(Path.Combine(AppContext.BaseDirectory, "architecture-inventory.txt"), report.ToString(), cancellationToken);
        Assert.Equal(["src/ArchitectureGuardrails/ArchitectureGuardrails.csproj", "src/SampleApp/SampleApp.csproj"],
            projects.Select(project => project.ProjectPath.Replace('\\', '/')));
        ArchitectureInventory.Enforce(report, InventorySettings.Load(Path.Combine(AppContext.BaseDirectory, "testsettings.json")));
    }

    [Fact]
    public void CoveredProjectUsesEvaluatedAssemblyIdentityAndActualTestMethods()
    {
        var report = ArchitectureInventory.CreateReport([SampleProject("RenamedProject.csproj")], [typeof(ArchitectureExamples)], IsXunitTest);

        var entry = Assert.Single(report.Entries);
        Assert.Equal(6, entry.TestCount);
        Assert.True(report.IsFullyCovered);
        Assert.Equal("GREEN RenamedProject.csproj [SampleApp]: 6 architecture test methods", report.ToString());
        ArchitectureInventory.Enforce(report, new(true));
    }

    [Fact]
    public void UncoveredProjectWarnsByDefaultAndFailsInStrictMode()
    {
        var report = ArchitectureInventory.CreateReport([SampleProject("Uncovered.csproj")], [typeof(ArchitectureInventoryTests)], IsXunitTest);

        var uncovered = Assert.Single(report.Uncovered);
        Assert.False(report.IsFullyCovered);
        Assert.StartsWith("RED Uncovered.csproj [SampleApp]: 0 architecture test methods", uncovered.ToString(), StringComparison.Ordinal);
        Assert.Contains("WARNING", uncovered.ToString(), StringComparison.Ordinal);
        ArchitectureInventory.Enforce(report, new(false));
        var failure = Assert.Throws<InvalidOperationException>(() => ArchitectureInventory.Enforce(report, new(true)));
        Assert.Contains("Uncovered.csproj", failure.Message, StringComparison.Ordinal);
        Assert.Contains("ArchitectureTestFor", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MarkerOnHelperMethodDoesNotCountAsATest()
    {
        Assert.Equal(0, ArchitectureInventory.CountTests(SampleProject("Sample.csproj"), [typeof(MarkerOnlyFixture)], IsXunitTest));
    }

    [Fact]
    public void PublicNestedTestClassesAreCounted()
    {
        Assert.Equal(1, ArchitectureInventory.CountTests(SampleProject("Sample.csproj"), [typeof(NestedRuleContainer.DomainRules)], IsXunitTest));
    }

    [Fact]
    public void InheritedTestMethodsCountForTheConcreteClassOnly()
    {
        Assert.Equal(1, ArchitectureInventory.CountTests(SampleProject("Sample.csproj"), [typeof(InheritedRuleBase), typeof(InheritedRule)], IsXunitTest));
    }

    [Fact]
    public void DuplicateTestTypesAreCountedOnce()
    {
        Assert.Equal(6, ArchitectureInventory.CountTests(SampleProject("Sample.csproj"), [typeof(ArchitectureExamples), typeof(ArchitectureExamples)], IsXunitTest));
    }

    [Fact]
    public void MissingProjectOutputDoesNotCount()
    {
        var project = SampleProject("Other.csproj") with { TargetPath = Path.Combine(AppContext.BaseDirectory, "other", "SampleApp.dll") };

        Assert.Equal(0, ArchitectureInventory.CountTests(project, [typeof(ArchitectureExamples)], IsXunitTest));
    }

    [Fact]
    public void FrameworkPredicateRecognizesTheoryButNotPlainMethods()
    {
        Assert.True(IsXunitTest(typeof(ReflectionMetadataTests).GetMethod(nameof(ReflectionMetadataTests.NamespaceMatchingRespectsSegmentsAndCase))!));
        Assert.False(IsXunitTest(typeof(MarkerOnlyFixture).GetMethod(nameof(MarkerOnlyFixture.MarkedHelperWithoutFactOrTheory))!));
    }

    [Fact]
    public void IncorrectEvaluatedAssemblyNameFailsActionably()
    {
        var project = SampleProject("Renamed.csproj") with { AssemblyName = "OutdatedName" };
        var failure = Assert.Throws<InvalidOperationException>(() =>
            ArchitectureInventory.CountTests(project, [typeof(ArchitectureExamples)], IsXunitTest));

        Assert.Contains("Rebuild", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EmptyProjectInventoryCannotSilentlyPass()
    {
        Assert.Throws<InvalidOperationException>(() => ArchitectureInventory.CreateReport([], [typeof(ArchitectureExamples)], IsXunitTest));
    }

    [Fact]
    public void NullProjectEntriesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => ArchitectureInventory.CreateReport([null!], [typeof(ArchitectureExamples)], IsXunitTest));
    }

    [Fact]
    public void MarkerTypeIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ArchitectureTestForAttribute(null!));
    }

    [Theory]
    [InlineData("{}", false)]
    [InlineData("{\"EnforceCoverage\":false}", false)]
    [InlineData("{\"EnforceCoverage\":true}", true)]
    public void ConfigurationSupportsWarningAndStrictModes(string json, bool strict)
    {
        Assert.Equal(strict, InventorySettings.Parse(json).EnforceCoverage);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"EnforceCoverage\":\"true\"}")]
    [InlineData("{\"EnforceCoverage\":null}")]
    [InlineData("{\"EnforceCoverag\":true}")]
    [InlineData("{\"EnforceCoverage\":true,\"EnforceCoverage\":false}")]
    [InlineData("not json")]
    public void InvalidConfigurationProvidesActionableFailure(string json)
    {
        var failure = Assert.Throws<InvalidOperationException>(() => InventorySettings.Parse(json));

        Assert.Contains("testsettings.json", failure.Message, StringComparison.Ordinal);
        Assert.Contains("EnforceCoverage", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ConfigurationFileIsLoaded()
    {
        var path = Path.Combine(Path.GetTempPath(), $"architecture-settings-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{\"EnforceCoverage\":true}");

            Assert.True(InventorySettings.Load(path).EnforceCoverage);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void MissingConfigurationProvidesActionableFailure()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => InventorySettings.Load(
            Path.Combine(AppContext.BaseDirectory, "missing-settings.json")));

        Assert.Contains("CopyToOutputDirectory", failure.Message, StringComparison.Ordinal);
    }

    private static bool IsXunitTest(MethodInfo method) =>
        method.GetCustomAttributes<FactAttribute>().Any(attribute => attribute.Skip is null && !attribute.Explicit);

    private static EvaluatedProject SampleProject(string path) => new(path,
        typeof(OrderEntity).Assembly.GetName().Name!, typeof(OrderEntity).Assembly.Location);
}
