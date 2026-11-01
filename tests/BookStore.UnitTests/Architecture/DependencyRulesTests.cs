using System.Reflection;
using BookStore.Api.Middleware;
using BookStore.Application.Common.Exceptions;
using BookStore.Domain.Common;
using BookStore.Infrastructure;
using FluentAssertions;

namespace BookStore.UnitTests.Architecture;

public class DependencyRulesTests
{
    public static TheoryData<Assembly, string[]> Rules => new()
    {
        { typeof(DomainException).Assembly, [] },
        { typeof(AppException).Assembly, ["BookStore.Domain"] },
        { typeof(DependencyInjection).Assembly, ["BookStore.Application", "BookStore.Domain"] },
        { typeof(CorrelationIdMiddleware).Assembly, ["BookStore.Application", "BookStore.Infrastructure", "BookStore.Domain"] },
    };

    [Theory]
    [MemberData(nameof(Rules))]
    public void Project_ReferencesOnlyAllowedProjects(Assembly assembly, string[] allowed)
    {
        var referenced = assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(n => n.StartsWith("BookStore."));

        referenced.Should().BeSubsetOf(allowed);
    }
}
