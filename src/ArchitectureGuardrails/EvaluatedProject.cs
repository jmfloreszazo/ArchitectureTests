namespace ArchitectureGuardrails;

/// <summary>Describes one non-test project using evaluated MSBuild properties.</summary>
/// <param name="ProjectPath">The project path displayed in diagnostics.</param>
/// <param name="AssemblyName">The evaluated AssemblyName property, without extension.</param>
/// <param name="TargetPath">The evaluated absolute output assembly path.</param>
public sealed record EvaluatedProject(string ProjectPath, string AssemblyName, string TargetPath);
