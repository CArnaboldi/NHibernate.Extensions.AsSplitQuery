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

    public static bool IsFetchMethod(MethodInfo method)
    {
        return method.IsGenericMethod
            && FetchMethodNames.Contains(method.Name)
            && method.DeclaringType == typeof(EagerFetchingExtensionMethods);
    }
}
