using System.Reflection;
using System.Xml.Linq;
using FluentAssertions;
using NetArchTest.Rules;

namespace Errify.Tests.Architecture;

[Trait("Category", "Unit")]
public sealed class CleanArchitectureTests
{
    private static readonly string[] Modules =
    [
        "Identity",
        "UserProfile",
        "Learning",
        "QuestionBank",
        "ErrorAnalysis",
        "AdaptiveLearning",
        "AIIntegration",
        "Gamification",
        "Notifications",
        "Analytics",
        "Dictation"
    ];

    private static readonly string[] Layers =
    [
        "Domain",
        "Application",
        "Infrastructure",
        "Contracts"
    ];

    [Fact]
    public void AllExpectedArchitectureAssemblies_ShouldBeLoadedForVerification()
    {
        Dictionary<string, Assembly> assemblies = LoadArchitectureAssemblies();

        assemblies.Should().ContainKey("Errify.SharedKernel");

        foreach (string module in Modules)
        {
            foreach (string layer in Layers)
            {
                string expectedName = $"Errify.{module}.{layer}";
                assemblies.Should().ContainKey(expectedName);
            }
        }
    }

    [Fact]
    public void SharedKernel_ShouldNotDependOnEfCoreOrAnyModuleOrHost()
    {
        Dictionary<string, Assembly> assemblies = LoadArchitectureAssemblies();
        Assembly sharedKernel = assemblies["Errify.SharedKernel"];

        string[] forbiddenPrefixes =
        [
            "Microsoft.EntityFrameworkCore",
            "Npgsql",
            "Microsoft.AspNetCore",
            "Serilog",
            "OpenTelemetry",
            "Errify.Api",
            "Errify.Web",
            .. Modules.Select(static m => $"Errify.{m}")
        ];

        TestResult archResult = Types.InAssembly(sharedKernel)
            .ShouldNot()
            .HaveDependencyOnAny(forbiddenPrefixes)
            .GetResult();

        archResult.IsSuccessful.Should().BeTrue(
            $"SharedKernel must stay pure without EF Core, Host, or Module dependencies. Failing: {FormatFailing(archResult)}");

        string[] referencedNames = sharedKernel.GetReferencedAssemblies()
            .Select(static a => a.Name ?? string.Empty)
            .ToArray();

        referencedNames.Should().NotContain(name =>
            forbiddenPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)));

        string csprojPath = Path.Combine(FindSolutionRoot(), "src", "SharedKernel", "Errify.SharedKernel", "Errify.SharedKernel.csproj");
        (string[] projectRefs, string[] packageRefs) = ReadCsprojReferences(csprojPath);

        projectRefs.Should().BeEmpty("SharedKernel cannot reference any module or host project.");
        packageRefs.Should().NotContain(pkg =>
            pkg.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase) ||
            pkg.StartsWith("Npgsql", StringComparison.OrdinalIgnoreCase) ||
            pkg.StartsWith("Serilog", StringComparison.OrdinalIgnoreCase) ||
            pkg.StartsWith("OpenTelemetry", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void DomainLayers_ShouldNotDependOnEfCoreApplicationInfrastructureOrHost()
    {
        Dictionary<string, Assembly> assemblies = LoadArchitectureAssemblies();
        string solutionRoot = FindSolutionRoot();

        foreach (string module in Modules)
        {
            string assemblyName = $"Errify.{module}.Domain";
            Assembly domainAssembly = assemblies[assemblyName];

            string[] forbiddenPrefixes =
            [
                "Microsoft.EntityFrameworkCore",
                "Npgsql",
                "Microsoft.AspNetCore",
                "Microsoft.AspNetCore.SignalR",
                "Serilog",
                "OpenTelemetry",
                "Errify.Api",
                "Errify.Web",
                .. Modules.SelectMany(static m => new[]
                {
                    $"Errify.{m}.Application",
                    $"Errify.{m}.Infrastructure"
                })
            ];

            TestResult archResult = Types.InAssembly(domainAssembly)
                .ShouldNot()
                .HaveDependencyOnAny(forbiddenPrefixes)
                .GetResult();

            archResult.IsSuccessful.Should().BeTrue(
                $"{assemblyName} must not depend on EF Core, Application, or Infrastructure. Failing: {FormatFailing(archResult)}");

            string[] referencedNames = domainAssembly.GetReferencedAssemblies()
                .Select(static a => a.Name ?? string.Empty)
                .ToArray();

            referencedNames.Should().NotContain(
                name => forbiddenPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)),
                $"{assemblyName} assembly references violated Clean Architecture.");

            string csprojPath = Path.Combine(solutionRoot, "src", "Modules", module, assemblyName, $"{assemblyName}.csproj");
            (string[] projectRefs, string[] packageRefs) = ReadCsprojReferences(csprojPath);

            packageRefs.Should().NotContain(pkg =>
                pkg.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase) ||
                pkg.StartsWith("Npgsql", StringComparison.OrdinalIgnoreCase) ||
                pkg.StartsWith("Serilog", StringComparison.OrdinalIgnoreCase) ||
                pkg.StartsWith("OpenTelemetry", StringComparison.OrdinalIgnoreCase));

            projectRefs.Should().NotContain(proj =>
                proj.Contains(".Application", StringComparison.OrdinalIgnoreCase) ||
                proj.Contains(".Infrastructure", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void ApplicationLayers_ShouldNotDependOnEfCoreOrInfrastructure()
    {
        Dictionary<string, Assembly> assemblies = LoadArchitectureAssemblies();
        string solutionRoot = FindSolutionRoot();

        foreach (string module in Modules)
        {
            string assemblyName = $"Errify.{module}.Application";
            Assembly appAssembly = assemblies[assemblyName];

            string[] forbiddenPrefixes =
            [
                "Microsoft.EntityFrameworkCore",
                "Npgsql",
                "Microsoft.AspNetCore",
                "Microsoft.AspNetCore.SignalR",
                "Serilog",
                "OpenTelemetry",
                "Errify.Api",
                "Errify.Web",
                .. Modules.Select(static m => $"Errify.{m}.Infrastructure")
            ];

            TestResult archResult = Types.InAssembly(appAssembly)
                .ShouldNot()
                .HaveDependencyOnAny(forbiddenPrefixes)
                .GetResult();

            archResult.IsSuccessful.Should().BeTrue(
                $"{assemblyName} must not depend on EF Core or Infrastructure. Failing: {FormatFailing(archResult)}");

            string[] referencedNames = appAssembly.GetReferencedAssemblies()
                .Select(static a => a.Name ?? string.Empty)
                .ToArray();

            referencedNames.Should().NotContain(name =>
                forbiddenPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)));

            string csprojPath = Path.Combine(solutionRoot, "src", "Modules", module, assemblyName, $"{assemblyName}.csproj");
            (string[] projectRefs, string[] packageRefs) = ReadCsprojReferences(csprojPath);

            packageRefs.Should().NotContain(pkg =>
                pkg.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase) ||
                pkg.StartsWith("Npgsql", StringComparison.OrdinalIgnoreCase) ||
                pkg.StartsWith("Serilog", StringComparison.OrdinalIgnoreCase) ||
                pkg.StartsWith("OpenTelemetry", StringComparison.OrdinalIgnoreCase));

            projectRefs.Should().NotContain(proj =>
                proj.Contains(".Infrastructure", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void Modules_ShouldNotDirectlyReferenceOtherModulesInternalsExceptContracts()
    {
        Dictionary<string, Assembly> assemblies = LoadArchitectureAssemblies();
        string solutionRoot = FindSolutionRoot();

        foreach (string module in Modules)
        {
            string[] otherModuleInternalPrefixes = Modules
                .Where(m => !string.Equals(m, module, StringComparison.Ordinal))
                .SelectMany(static other => new[]
                {
                    $"Errify.{other}.Domain",
                    $"Errify.{other}.Application",
                    $"Errify.{other}.Infrastructure"
                })
                .ToArray();

            foreach (string layer in Layers)
            {
                string assemblyName = $"Errify.{module}.{layer}";
                Assembly moduleAssembly = assemblies[assemblyName];

                TestResult archResult = Types.InAssembly(moduleAssembly)
                    .ShouldNot()
                    .HaveDependencyOnAny(otherModuleInternalPrefixes)
                    .GetResult();

                archResult.IsSuccessful.Should().BeTrue(
                    $"{assemblyName} may only reference other modules via *.Contracts. Failing: {FormatFailing(archResult)}");

                string[] referencedNames = moduleAssembly.GetReferencedAssemblies()
                    .Select(static a => a.Name ?? string.Empty)
                    .ToArray();

                referencedNames.Should().NotContain(
                    name => otherModuleInternalPrefixes.Contains(name, StringComparer.OrdinalIgnoreCase),
                    $"{assemblyName} assembly metadata references another module's internal layer.");

                string csprojPath = Path.Combine(solutionRoot, "src", "Modules", module, assemblyName, $"{assemblyName}.csproj");
                (string[] projectRefs, _) = ReadCsprojReferences(csprojPath);

                projectRefs.Should().NotContain(
                    proj => otherModuleInternalPrefixes.Any(prefix => proj.Contains(prefix, StringComparison.OrdinalIgnoreCase)),
                    $"{assemblyName}.csproj references another module's internal layer.");
            }
        }
    }

    [Fact]
    public void ObservabilityPackages_ShouldOnlyBeReferencedInApiHost()
    {
        string solutionRoot = FindSolutionRoot();
        List<string> nonApiCsprojs =
        [
            Path.Combine(solutionRoot, "src", "SharedKernel", "Errify.SharedKernel", "Errify.SharedKernel.csproj"),
            Path.Combine(solutionRoot, "src", "Host", "Errify.Web", "Errify.Web.csproj")
        ];

        foreach (string module in Modules)
        {
            foreach (string layer in Layers)
            {
                string assemblyName = $"Errify.{module}.{layer}";
                nonApiCsprojs.Add(Path.Combine(solutionRoot, "src", "Modules", module, assemblyName, $"{assemblyName}.csproj"));
            }
        }

        foreach (string csprojPath in nonApiCsprojs)
        {
            (_, string[] packageRefs) = ReadCsprojReferences(csprojPath);
            packageRefs.Should().NotContain(
                pkg => pkg.StartsWith("Serilog", StringComparison.OrdinalIgnoreCase) ||
                       pkg.StartsWith("OpenTelemetry", StringComparison.OrdinalIgnoreCase),
                $"{csprojPath} must not reference Serilog or OpenTelemetry directly; observability belongs strictly in Host (Errify.Api).");
        }

        string apiCsprojPath = Path.Combine(solutionRoot, "src", "Host", "Errify.Api", "Errify.Api.csproj");
        (_, string[] apiPackages) = ReadCsprojReferences(apiCsprojPath);
        apiPackages.Should().Contain("Serilog.AspNetCore");
        apiPackages.Should().Contain("OpenTelemetry.Extensions.Hosting");
    }

    private static Dictionary<string, Assembly> LoadArchitectureAssemblies()
    {
        var loaded = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);

        foreach (string dllPath in Directory.EnumerateFiles(AppContext.BaseDirectory, "Errify.*.dll"))
        {
            string fileName = Path.GetFileNameWithoutExtension(dllPath);
            if (fileName.Equals("Errify.Tests", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            AssemblyName assemblyName = AssemblyName.GetAssemblyName(dllPath);
            Assembly assembly = Assembly.Load(assemblyName);
            loaded[fileName] = assembly;
        }

        return loaded;
    }

    private static (string[] ProjectReferences, string[] PackageReferences) ReadCsprojReferences(string csprojPath)
    {
        File.Exists(csprojPath).Should().BeTrue($"Expected csproj at {csprojPath}");
        XDocument doc = XDocument.Load(csprojPath);

        string[] projectRefs = doc.Descendants("ProjectReference")
            .Select(static e => e.Attribute("Include")?.Value ?? string.Empty)
            .Where(static v => !string.IsNullOrWhiteSpace(v))
            .ToArray();

        string[] packageRefs = doc.Descendants("PackageReference")
            .Select(static e => e.Attribute("Include")?.Value ?? string.Empty)
            .Where(static v => !string.IsNullOrWhiteSpace(v))
            .ToArray();

        return (projectRefs, packageRefs);
    }

    private static string FindSolutionRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Errify.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Could not locate Errify.sln root directory.");
    }

    private static string FormatFailing(TestResult result)
    {
        return result.FailingTypeNames is { Count: > 0 }
            ? string.Join(", ", result.FailingTypeNames)
            : "none";
    }
}
