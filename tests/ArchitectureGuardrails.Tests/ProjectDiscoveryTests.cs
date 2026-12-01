using System.Reflection;
using System.Reflection.Emit;

namespace ArchitectureGuardrails.Tests;

public sealed class ProjectDiscoveryTests
{
    [Fact]
    public void RootDiscoveryDoesNotDependOnWorkingDirectory()
    {
        var root = ProjectDiscovery.FindRepositoryRoot(AppContext.BaseDirectory, "ArchitectureGuardrails.slnx", "global.json");

        Assert.True(File.Exists(Path.Combine(root, "ArchitectureGuardrails.slnx")));
        Assert.Equal(root, ProjectDiscovery.FindRepositoryRoot(Path.Combine(root, "tests"), "ArchitectureGuardrails.slnx", "global.json"));
    }

    [Fact]
    public void RootDiscoveryAcceptsDirectoryMarkers()
    {
        var root = ProjectDiscovery.FindRepositoryRoot(AppContext.BaseDirectory, "ArchitectureGuardrails.slnx");

        Assert.Equal(root, ProjectDiscovery.FindRepositoryRoot(AppContext.BaseDirectory, "src", "tests"));
    }

    [Fact]
    public void RootDiscoveryFailsActionablyWithoutMarkers()
    {
        Assert.Throws<ArgumentException>(() => ProjectDiscovery.FindRepositoryRoot(AppContext.BaseDirectory));
        var failure = Assert.Throws<InvalidOperationException>(() =>
            ProjectDiscovery.FindRepositoryRoot(AppContext.BaseDirectory, $"missing-{Guid.NewGuid():N}.marker"));
        Assert.Contains("missing-", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ProjectSearchSkipsExcludedDirectoriesIgnoringCase()
    {
        var root = Directory.CreateTempSubdirectory("architecture-discovery-").FullName;
        try
        {
            foreach (var relative in new[] { "Root.csproj", "src/App/App.csproj", "bin/Ignored.csproj", "Obj/Ignored.csproj", "node_modules/Ignored.csproj" })
            {
                var path = Path.Combine(root, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, "<Project />");
            }

            var excluded = new HashSet<string>(ProjectDiscoveryOptions.DefaultExcludedDirectoryNames, StringComparer.OrdinalIgnoreCase);
            var found = ProjectDiscovery.FindProjectFiles(root, excluded)
                .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
                .Order(StringComparer.Ordinal);

            Assert.Equal(["Root.csproj", "src/App/App.csproj"], found);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task DiscoveryValidatesOptions()
    {
        var root = AppContext.BaseDirectory;
        var cancellationToken = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<ArgumentException>(() => ProjectDiscovery.DiscoverAsync(root, new() { Configuration = " " }, cancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            ProjectDiscovery.DiscoverAsync(root, new() { Configuration = "Release", MaxDegreeOfParallelism = 0 }, cancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            ProjectDiscovery.DiscoverAsync(root, new() { Configuration = "Release", EvaluationTimeout = TimeSpan.Zero }, cancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ProjectDiscovery.DiscoverAsync(Path.Combine(root, $"missing-{Guid.NewGuid():N}"), new() { Configuration = "Release" }, cancellationToken));
    }

    [Fact]
    public async Task MissingDotNetExecutableFailsActionably()
    {
        var root = Directory.CreateTempSubdirectory("architecture-dotnet-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(root, "Probe.csproj"), "<Project />");
            var options = new ProjectDiscoveryOptions { Configuration = "Release", DotNetPath = Path.Combine(root, "missing-dotnet") };

            var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                ProjectDiscovery.DiscoverAsync(root, options, TestContext.Current.CancellationToken));

            Assert.Contains("DotNetPath", failure.Message, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ConfiguredDotNetPathWins()
    {
        Assert.Equal("custom-dotnet", ProjectDiscovery.ResolveDotNet("custom-dotnet"));
        Assert.False(string.IsNullOrWhiteSpace(ProjectDiscovery.ResolveDotNet(null)));
    }

    [Fact]
    public void OptionsUseTheTestAssemblyConfiguration()
    {
        var assembly = typeof(ProjectDiscoveryTests).Assembly;

        Assert.Equal(assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration,
            ProjectDiscoveryOptions.ForAssembly(assembly).Configuration);
    }

    [Fact]
    public void OptionsRequireARecordedConfiguration()
    {
        var dynamicAssembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("NoConfiguration"), AssemblyBuilderAccess.Run);

        Assert.Throws<InvalidOperationException>(() => ProjectDiscoveryOptions.ForAssembly(dynamicAssembly));
    }

    [Fact]
    public void EvaluatedTestProjectIsExcludedRegardlessOfItsName()
    {
        var project = ProjectDiscovery.ParseEvaluation("Library.csproj", """
            {"Properties":{"IsTestProject":"true","AssemblyName":"OrdinaryLibrary","TargetPath":"unused"}}
            """);

        Assert.Null(project);
    }

    [Fact]
    public void EvaluatedProductProjectIsIncludedEvenWhenItsNameContainsTests()
    {
        var project = ProjectDiscovery.ParseEvaluation("Tests.csproj", """
            {"Properties":{"IsTestProject":"false","AssemblyName":"RenamedAssembly","TargetPath":"output.dll"}}
            """);

        Assert.NotNull(project);
        Assert.Equal("RenamedAssembly", project.AssemblyName);
        Assert.Equal("output.dll", project.TargetPath);
    }

    [Theory]
    [InlineData("""{"Properties":{"IsTestProject":"","AssemblyName":"Missing","TargetPath":""}}""")]
    [InlineData("""{"Properties":{"IsTestProject":"maybe","AssemblyName":"Name","TargetPath":"out.dll"}}""")]
    [InlineData("""{"Properties":{"AssemblyName":"Name"}}""")]
    [InlineData("not json")]
    public void IncompleteEvaluationCannotSilentlyPass(string json)
    {
        Assert.Throws<InvalidOperationException>(() => ProjectDiscovery.ParseEvaluation("Missing.csproj", json));
    }
}
