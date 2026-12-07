using System.Reflection;
using NetArchTest.Rules;
using Xunit;

namespace FosolHat.ArchitectureTests;

// These tests keep the backend structure from drifting. If one fails, read its name: it says which rule was broken.
public class ModuleArchitectureTests
{
    private static readonly string[] ModuleNames =
        ["Identity", "Catalog", "Cycles", "Ordering", "Supply", "Fulfillment", "Money", "Notifications", "Support", "Settings"];

    public static TheoryData<string> Modules => new(ModuleNames);

    [Theory]
    [MemberData(nameof(Modules))]
    public void Entities_do_not_use_the_database_web_or_services(string module)
    {
        var root = $"FosolHat.Modules.{module}";

        var result = Types.InAssembly(LoadModule(module))
            .That().ResideInNamespace($"{root}.Entities")
            .ShouldNot().HaveDependencyOnAny(
                $"{root}.Data", $"{root}.Services", $"{root}.Controllers", $"{root}.Dtos",
                "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql", "Hangfire")
            .GetResult();

        AssertPassed(result);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Controllers_do_not_use_the_database_directly(string module)
    {
        var root = $"FosolHat.Modules.{module}";

        var result = Types.InAssembly(LoadModule(module))
            .That().ResideInNamespace($"{root}.Controllers")
            .ShouldNot().HaveDependencyOnAny(
                $"{root}.Data", $"{root}.Repositories", "Microsoft.EntityFrameworkCore", "Npgsql")
            .GetResult();

        AssertPassed(result);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Services_use_repository_interfaces_not_the_database(string module)
    {
        var root = $"FosolHat.Modules.{module}";

        var result = Types.InAssembly(LoadModule(module))
            .That().ResideInNamespace($"{root}.Services").Or().ResideInNamespace($"{root}.Repositories")
            .ShouldNot().HaveDependencyOnAny(
                $"{root}.Data", $"{root}.Controllers", "Microsoft.EntityFrameworkCore", "Npgsql", "Microsoft.AspNetCore")
            .GetResult();

        AssertPassed(result);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Dtos_do_not_use_web_or_database_types(string module)
    {
        var root = $"FosolHat.Modules.{module}";

        var result = Types.InAssembly(LoadModule(module))
            .That().ResideInNamespace($"{root}.Dtos")
            .ShouldNot().HaveDependencyOnAny(
                $"{root}.Data", $"{root}.Controllers", "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore")
            .GetResult();

        AssertPassed(result);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Modules_do_not_reference_other_modules(string module)
    {
        var otherModules = LoadModule(module).GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => name.StartsWith("FosolHat.Modules.", StringComparison.Ordinal))
            .ToList();

        Assert.Empty(otherModules);
    }

    [Fact]
    public void Contracts_reference_only_the_shared_kernel()
    {
        AssertOnlyReferences(Assembly.Load("FosolHat.Contracts"), "FosolHat.SharedKernel");
    }

    [Fact]
    public void Shared_kernel_references_no_other_project()
    {
        AssertOnlyReferences(Assembly.Load("FosolHat.SharedKernel"));
    }

    private static Assembly LoadModule(string module) => Assembly.Load($"FosolHat.Modules.{module}");

    private static void AssertOnlyReferences(Assembly assembly, params string[] allowedProjects)
    {
        var notAllowed = assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => name.StartsWith("FosolHat.", StringComparison.Ordinal) && !allowedProjects.Contains(name))
            .ToList();

        Assert.Empty(notAllowed);
    }

    private static void AssertPassed(NetArchTest.Rules.TestResult result)
    {
        Assert.True(result.IsSuccessful, "Types breaking the rule: " + string.Join(", ", result.FailingTypeNames ?? []));
    }
}
