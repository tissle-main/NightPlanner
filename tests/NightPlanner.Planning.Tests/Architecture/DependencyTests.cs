using System.Reflection;
using NetArchTest.Rules;
using NightPlanner.Domain.Sites;
using NightPlanner.Planning.Geometry;
using ArchitectureResult = NetArchTest.Rules.TestResult;

namespace NightPlanner.Planning.Tests.Architecture;

public sealed class DependencyTests
{
    #region Static
    private static readonly string[] InfrastructureNamespaces = ["Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql"];

    private static ArchitectureResult CheckNoInfrastructureDependencies(Assembly assembly)
    {
        Types types = Types.InAssembly(assembly);
        ConditionList conditions = types.ShouldNot().HaveDependencyOnAny(InfrastructureNamespaces);
        return conditions.GetResult();
    }
    #endregion

    #region Instance
    [Test]
    public async Task Domain_DoesNotDependOnInfrastructure()
    {
        //Act
        ArchitectureResult result = CheckNoInfrastructureDependencies(typeof(Site).Assembly);

        //Assert
        await Assert.That(result.FailingTypeNames ?? []).IsEmpty();
    }

    [Test]
    public async Task Planning_DoesNotDependOnInfrastructure()
    {
        //Act
        ArchitectureResult result = CheckNoInfrastructureDependencies(typeof(AngularDistance).Assembly);

        //Assert
        await Assert.That(result.FailingTypeNames ?? []).IsEmpty();
    }
    #endregion
}