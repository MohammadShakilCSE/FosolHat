using System.Reflection;
using NetArchTest.Rules;
using Xunit;

namespace FosolHat.ArchitectureTests;

// These tests keep the Clean Architecture layers from drifting. If one fails, read its name: it says which rule was broken.
//
//   Api  ──►  Application  ──►  Domain
//    │             ▲
//    └──► Infrastructure (implements the Application interfaces)
public class LayerArchitectureTests
{
    private static readonly Assembly Domain = Assembly.Load("FosolHat.Domain");
    private static readonly Assembly Application = Assembly.Load("FosolHat.Application");
    private static readonly Assembly Infrastructure = Assembly.Load("FosolHat.Infrastructure");
    private static readonly Assembly Api = Assembly.Load("FosolHat.Api");

    // Business areas. Each has a folder in Domain, Application and Infrastructure (and in Api/Controllers).
    private static readonly string[] ModuleNames = ["Identity", "Catalog", "Settings", "Cycles", "Ordering", "Supply", "Fulfillment", "Money", "Notifications", "Support"];

    public static TheoryData<string> Modules => new(ModuleNames);

    [Fact]
    public void Domain_references_no_other_project()
    {
        AssertOnlyReferences(Domain);
    }

    [Fact]
    public void Application_references_only_the_domain()
    {
        AssertOnlyReferences(Application, "FosolHat.Domain");
    }

    [Fact]
    public void Infrastructure_references_only_application_and_domain()
    {
        AssertOnlyReferences(Infrastructure, "FosolHat.Application", "FosolHat.Domain");
    }

    [Fact]
    public void Domain_does_not_use_the_database_or_the_web()
    {
        var result = Types.InAssembly(Domain)
            .ShouldNot().HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql", "Microsoft.Extensions")
            .GetResult();

        AssertPassed(result);
    }

    [Fact]
    public void Application_does_not_use_the_database_or_the_web()
    {
        var result = Types.InAssembly(Application)
            .ShouldNot().HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql")
            .GetResult();

        AssertPassed(result);
    }

    [Fact]
    public void Controllers_do_not_use_infrastructure_or_the_database()
    {
        var result = Types.InAssembly(Api)
            .That().ResideInNamespace("FosolHat.Api.Controllers")
            .ShouldNot().HaveDependencyOnAny(
                "FosolHat.Infrastructure", "FosolHat.Application.Catalog.Interfaces", "FosolHat.Application.Identity.Interfaces",
                "FosolHat.Application.Settings.Interfaces", "FosolHat.Application.Ordering.Interfaces", "FosolHat.Application.Supply.Interfaces",
                "FosolHat.Application.Fulfillment.Interfaces", "FosolHat.Application.Money.Interfaces",
                "FosolHat.Application.Notifications.Interfaces", "FosolHat.Application.Support.Interfaces",
                "Microsoft.EntityFrameworkCore", "Npgsql")
            .GetResult();

        AssertPassed(result);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void A_business_area_does_not_use_another_business_area(string module)
    {
        var otherModules = ModuleNames.Where(name => name != module).ToArray();

        foreach (var assembly in new[] { Domain, Application, Infrastructure, Api })
        {
            var layer = assembly.GetName().Name!;
            var forbidden = otherModules.Select(other => $"{layer}.{other}")
                .Concat(otherModules.Select(other => $"FosolHat.Domain.{other}"))
                .Concat(otherModules.Select(other => $"FosolHat.Application.{other}"))
                .Distinct()
                .ToArray();

            var namespacePrefix = layer == "FosolHat.Api" ? $"{layer}.Controllers.{module}" : $"{layer}.{module}";

            var result = Types.InAssembly(assembly)
                .That().ResideInNamespace(namespacePrefix)
                .ShouldNot().HaveDependencyOnAny(forbidden)
                .GetResult();

            AssertPassed(result);
        }
    }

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
