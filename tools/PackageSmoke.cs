using ArchitectureGuardrails;

if (!ReflectionMetadata.IsInNamespace("Example.Domain.Child", "Example.Domain") ||
    ReflectionMetadata.IsInNamespace("Example.DomainExtra", "Example.Domain"))
{
    throw new InvalidOperationException("Namespace boundary check failed.");
}

var dependencies = ReflectionMetadata.SignatureDependencies(typeof(List<string>));
if (!dependencies.Contains(typeof(string)))
{
    throw new InvalidOperationException("Generic signature dependency was not detected.");
}

// Capturing a local lowers the lambda into a compiler-generated closure class.
Func<int> closure = () => dependencies.Count;
if (ReflectionMetadata.IsCompilerGenerated(typeof(string)) || !ReflectionMetadata.IsCompilerGenerated(closure.Method.DeclaringType!))
{
    throw new InvalidOperationException("Compiler-generated detection failed.");
}

// Discovery evaluates this consumer project itself with dotnet msbuild, using the packaged library.
var root = ProjectDiscovery.FindRepositoryRoot(AppContext.BaseDirectory, "Consumer.csproj");
var projects = await ProjectDiscovery.DiscoverAsync(root, new ProjectDiscoveryOptions { Configuration = "Release" });
if (projects.Count != 1 || projects[0].ProjectPath != "Consumer.csproj" || projects[0].AssemblyName != "Consumer")
{
    throw new InvalidOperationException($"Unexpected discovery result: {string.Join(", ", projects)}");
}

var report = ArchitectureInventory.CreateReport(projects, [], _ => false);
Console.WriteLine(report);
if (report.IsFullyCovered || report.Uncovered.Count != 1 || !report.ToString().StartsWith("RED", StringComparison.Ordinal))
{
    throw new InvalidOperationException("Uncovered project was incorrectly classified.");
}

ArchitectureInventory.Enforce(report, InventorySettings.Parse("""{"EnforceCoverage":false}"""));
var strictFailed = false;
try
{
    ArchitectureInventory.Enforce(report, new InventorySettings(true));
}
catch (InvalidOperationException)
{
    strictFailed = true;
}

if (!strictFailed)
{
    throw new InvalidOperationException("Strict inventory did not reject the uncovered project.");
}

Console.WriteLine("NuGet consumer passed: reflection boundaries, signatures, discovery and warning/strict inventory.");
