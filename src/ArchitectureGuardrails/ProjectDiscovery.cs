using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace ArchitectureGuardrails;

/// <summary>Finds non-test C# projects and evaluates their output identity with <c>dotnet msbuild</c>.</summary>
/// <remarks>
/// Evaluation starts the .NET SDK selected for the repository (global.json applies); it does not restore or build.
/// Build the projects before counting registrations: a missing output counts as uncovered. Only use it on trusted
/// repositories, because MSBuild evaluation runs project logic.
/// </remarks>
public static class ProjectDiscovery
{
    /// <summary>Returns the nearest directory, starting at <paramref name="startDirectory"/>, that contains every marker file or directory.</summary>
    /// <param name="startDirectory">The first directory to inspect, usually <see cref="AppContext.BaseDirectory"/>.</param>
    /// <param name="markers">File or directory names that identify the repository root, for example a solution file and global.json.</param>
    public static string FindRepositoryRoot(string startDirectory, params string[] markers)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(startDirectory);
        ArgumentNullException.ThrowIfNull(markers);
        if (markers.Length == 0 || markers.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Specify at least one non-empty marker file or directory name.", nameof(markers));
        }

        for (var directory = new DirectoryInfo(startDirectory); directory is not null; directory = directory.Parent)
        {
            if (markers.All(marker => File.Exists(Path.Combine(directory.FullName, marker))
                || Directory.Exists(Path.Combine(directory.FullName, marker))))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException($"Cannot locate a directory containing {string.Join(", ", markers)} above '{startDirectory}'. Run tests from a repository build.");
    }

    /// <summary>Evaluates every non-test <c>.csproj</c> below <paramref name="root"/>, ordered by relative path.</summary>
    /// <remarks>Projects whose evaluated IsTestProject is true are excluded regardless of their name.</remarks>
    public static async Task<IReadOnlyList<EvaluatedProject>> DiscoverAsync(string root, ProjectDiscoveryOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.Configuration);
        ArgumentNullException.ThrowIfNull(options.Properties);
        ArgumentNullException.ThrowIfNull(options.ExcludedDirectoryNames);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.EvaluationTimeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxDegreeOfParallelism, 1);
        if (options.Properties.Keys.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("MSBuild property names cannot be empty.", nameof(options));
        }

        var fullRoot = Path.GetFullPath(root);
        if (!Directory.Exists(fullRoot))
        {
            throw new InvalidOperationException($"Repository root '{fullRoot}' does not exist.");
        }

        var excluded = new HashSet<string>(options.ExcludedDirectoryNames, StringComparer.OrdinalIgnoreCase);
        var files = FindProjectFiles(fullRoot, excluded).Order(StringComparer.Ordinal).ToArray();
        var dotnet = ResolveDotNet(options.DotNetPath);
        var results = new EvaluatedProject?[files.Length];
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = options.MaxDegreeOfParallelism, CancellationToken = cancellationToken };
        await Parallel.ForEachAsync(Enumerable.Range(0, files.Length), parallel, async (index, token) =>
            results[index] = await EvaluateAsync(fullRoot, files[index], options, dotnet, token).ConfigureAwait(false)).ConfigureAwait(false);

        return results.OfType<EvaluatedProject>().ToArray();
    }

    internal static EvaluatedProject? ParseEvaluation(string projectPath, string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var properties = document.RootElement.GetProperty("Properties");
            var isTestProject = properties.GetProperty("IsTestProject").GetString();
            if (string.Equals(isTestProject, "true", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (!string.IsNullOrEmpty(isTestProject) && !string.Equals(isTestProject, "false", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"'{projectPath}' has invalid evaluated IsTestProject '{isTestProject}'.");
            }

            var name = properties.GetProperty("AssemblyName").GetString();
            var target = properties.GetProperty("TargetPath").GetString();
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(target))
            {
                throw new InvalidOperationException($"'{projectPath}' has no evaluated AssemblyName or TargetPath. Specify a supported target framework (for multi-targeted projects, pass TargetFramework in ProjectDiscoveryOptions.Properties) and build the project.");
            }

            return new(projectPath, name, target);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException)
        {
            throw new InvalidOperationException($"Could not read evaluated MSBuild properties for '{projectPath}'. Run dotnet msbuild -getProperty:IsTestProject,AssemblyName,TargetPath to diagnose.", exception);
        }
    }

    internal static IEnumerable<string> FindProjectFiles(string directory, IReadOnlySet<string> excludedDirectoryNames)
    {
        foreach (var file in Directory.EnumerateFiles(directory, "*.csproj"))
        {
            yield return file;
        }

        foreach (var child in Directory.EnumerateDirectories(directory))
        {
            if (excludedDirectoryNames.Contains(Path.GetFileName(child))
                || (File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0)
            {
                continue;
            }

            foreach (var file in FindProjectFiles(child, excludedDirectoryNames))
            {
                yield return file;
            }
        }
    }

    internal static string ResolveDotNet(string? configured)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured;
        }

        if (Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } hostPath && File.Exists(hostPath))
        {
            return hostPath;
        }

        if (Environment.ProcessPath is { } processPath
            && string.Equals(Path.GetFileNameWithoutExtension(processPath), "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            return processPath;
        }

        var executable = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
        if (Environment.GetEnvironmentVariable("DOTNET_ROOT") is { Length: > 0 } dotnetRoot
            && File.Exists(Path.Combine(dotnetRoot, executable)))
        {
            return Path.Combine(dotnetRoot, executable);
        }

        return "dotnet";
    }

    private static async Task<EvaluatedProject?> EvaluateAsync(string root, string file, ProjectDiscoveryOptions options, string dotnet, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(dotnet)
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        start.ArgumentList.Add("msbuild");
        start.ArgumentList.Add(file);
        start.ArgumentList.Add("-nologo");
        start.ArgumentList.Add("-nodeReuse:false");
        start.ArgumentList.Add("-getProperty:IsTestProject,AssemblyName,TargetPath");
        start.ArgumentList.Add($"-property:Configuration={options.Configuration}");
        foreach (var property in options.Properties.OrderBy(property => property.Key, StringComparer.Ordinal))
        {
            start.ArgumentList.Add($"-property:{property.Key}={property.Value}");
        }

        Process process;
        try
        {
            process = Process.Start(start) ?? throw new InvalidOperationException($"Could not start '{dotnet} msbuild'.");
        }
        catch (Win32Exception exception)
        {
            throw new InvalidOperationException($"Could not start '{dotnet} msbuild'. Install the .NET SDK selected by global.json or set ProjectDiscoveryOptions.DotNetPath.", exception);
        }

        using (process)
        {
            var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(options.EvaluationTimeout);
            try
            {
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                if (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }

                throw new TimeoutException($"Evaluating '{file}' took longer than {options.EvaluationTimeout}. Increase ProjectDiscoveryOptions.EvaluationTimeout or check the SDK installation.");
            }

            var text = await stdout.ConfigureAwait(false);
            var error = await stderr.ConfigureAwait(false);
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"Cannot evaluate '{file}' with MSBuild (exit {process.ExitCode}). Restore it first. {error}{text}");
            }

            var project = ParseEvaluation(Path.GetRelativePath(root, file), text);
            return project is null
                ? null
                : project with { TargetPath = Path.GetFullPath(project.TargetPath, Path.GetDirectoryName(file)!) };
        }
    }
}
