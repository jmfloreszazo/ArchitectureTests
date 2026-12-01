using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace ArchitectureGuardrails;

/// <summary>Counts explicitly marked test methods against evaluated project output identities.</summary>
public static class ArchitectureInventory
{
    /// <summary>Counts distinct marked methods accepted by the caller's test-framework predicate.</summary>
    /// <remarks>Checks assembly name and module identity, not file location. Missing outputs count as uncovered.
    /// Public nested test classes are included; abstract and open generic classes are not.</remarks>
    public static int CountTests(EvaluatedProject project, IEnumerable<Type> testTypes, Func<MethodInfo, bool> isTestMethod)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(testTypes);
        ArgumentNullException.ThrowIfNull(isTestMethod);
        return Count(project, FindRegisteredTests(testTypes, isTestMethod));
    }

    /// <summary>Creates GREEN/RED entries for each project, reading every output assembly once.</summary>
    /// <remarks>Throws for an empty inventory. A method count is not execution or behavioral coverage evidence.</remarks>
    public static InventoryReport CreateReport(IEnumerable<EvaluatedProject> projects, IEnumerable<Type> testTypes, Func<MethodInfo, bool> isTestMethod)
    {
        ArgumentNullException.ThrowIfNull(projects);
        ArgumentNullException.ThrowIfNull(testTypes);
        ArgumentNullException.ThrowIfNull(isTestMethod);
        var projectList = projects.ToArray();
        if (projectList.Length == 0)
        {
            throw new InvalidOperationException("No non-test projects were discovered. Check the repository root and evaluated IsTestProject properties.");
        }

        if (projectList.Any(project => project is null))
        {
            throw new ArgumentException("The project inventory cannot contain null entries.", nameof(projects));
        }

        var registrations = FindRegisteredTests(testTypes, isTestMethod);
        return new(projectList.Select(project => new InventoryEntry(project, Count(project, registrations))).ToArray());
    }

    /// <summary>Throws for uncovered projects only when enforcement is enabled; otherwise uncovered entries remain warnings.</summary>
    public static void Enforce(InventoryReport report, InventorySettings settings)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.EnforceCoverage && !report.IsFullyCovered)
        {
            throw new InvalidOperationException("Architecture inventory enforcement failed. Build each project and add ArchitectureTestFor to at least one executable test method per non-test assembly."
                + Environment.NewLine + report);
        }
    }

    private static (MethodInfo Method, Type[] Markers)[] FindRegisteredTests(IEnumerable<Type> testTypes, Func<MethodInfo, bool> isTestMethod) =>
        testTypes.Where(type => type is { IsVisible: true, IsAbstract: false, ContainsGenericParameters: false })
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            .Distinct()
            .Where(method => !method.IsAbstract && !method.ContainsGenericParameters)
            .Select(method => (Method: method, Markers: method.GetCustomAttributes<ArchitectureTestForAttribute>()
                .Select(attribute => attribute.MarkerType).ToArray()))
            .Where(registration => registration.Markers.Length > 0 && isTestMethod(registration.Method))
            .ToArray();

    private static int Count(EvaluatedProject project, (MethodInfo Method, Type[] Markers)[] registrations)
    {
        if (!File.Exists(project.TargetPath))
        {
            return 0;
        }

        var identity = AssemblyName.GetAssemblyName(project.TargetPath);
        if (!string.Equals(identity.Name, project.AssemblyName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{project.ProjectPath}: evaluated AssemblyName does not match '{project.TargetPath}'. Rebuild the project.");
        }

        Guid moduleId;
        using (var stream = File.OpenRead(project.TargetPath))
        using (var reader = new PEReader(stream))
        {
            var metadata = reader.GetMetadataReader();
            moduleId = metadata.GetGuid(metadata.GetModuleDefinition().Mvid);
        }

        return registrations.Count(registration => registration.Markers.Any(marker =>
            string.Equals(marker.Assembly.GetName().Name, project.AssemblyName, StringComparison.Ordinal)
            && marker.Module.ModuleVersionId == moduleId));
    }
}
