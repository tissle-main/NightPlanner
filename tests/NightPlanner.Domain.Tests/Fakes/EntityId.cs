using System.Reflection;

namespace NightPlanner.Domain.Tests.Fakes;

internal static class EntityId
{
    public static T Assign<T>(T entity, int id) where T : class
    {
        PropertyInfo property = typeof(T).GetProperty("Id") ?? throw new InvalidOperationException($"{typeof(T).Name} has no Id property.");
        property.SetValue(entity, id);
        return entity;
    }
}