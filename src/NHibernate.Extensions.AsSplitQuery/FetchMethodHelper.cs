using NHibernate.Linq;
using System.Collections.Generic;
using System.Reflection;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Shared helper for identifying NHibernate fetch methods in expression trees.
/// </summary>
internal static class FetchMethodHelper
{
    private static readonly HashSet<string> FetchMethodNames = new()
    {
        nameof(EagerFetchingExtensionMethods.Fetch),
        nameof(EagerFetchingExtensionMethods.FetchMany),
        nameof(EagerFetchingExtensionMethods.ThenFetch),
        nameof(EagerFetchingExtensionMethods.ThenFetchMany)
    };

    private static readonly HashSet<string> CollectionFetchMethodNames = new()
    {
        nameof(EagerFetchingExtensionMethods.FetchMany),
        nameof(EagerFetchingExtensionMethods.ThenFetchMany)
    };

    public static bool IsFetchMethod(MethodInfo method)
    {
        return method.IsGenericMethod
            && FetchMethodNames.Contains(method.Name)
            && method.DeclaringType == typeof(EagerFetchingExtensionMethods);
    }

    /// <summary>
    /// True for FetchMany/ThenFetchMany — the only fetches that can produce a cartesian product
    /// and therefore the only ones worth splitting into a separate query.
    /// </summary>
    public static bool IsCollectionFetch(MethodInfo method)
    {
        return IsFetchMethod(method) && CollectionFetchMethodNames.Contains(method.Name);
    }

    public static bool IsThenFetch(MethodInfo method) => method.Name.StartsWith("Then");
}
