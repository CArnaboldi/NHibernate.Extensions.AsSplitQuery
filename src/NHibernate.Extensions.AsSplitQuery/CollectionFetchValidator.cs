using System;
using System.Reflection;
using NHibernate.Persister.Collection;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Refuses the collection mappings a split query cannot reproduce faithfully.
/// </summary>
/// <remarks>
/// A split query reloads a collection with <c>session.Query&lt;TChild&gt;().Where(c =&gt; ids.Contains(c.Parent.Id))</c>.
/// That statement carries none of the mapping's own restrictions — no <c>where</c> fragment, no
/// <c>order-by</c>, no index column — so for those mappings the hydrated collection would differ
/// from what a join fetch produces. Silently handing back a different collection is the one failure
/// mode a caller cannot detect, so each case is rejected with the reason and the way out.
/// </remarks>
internal static class CollectionFetchValidator
{
    private static readonly PropertyInfo? HasWhereProperty = typeof(AbstractCollectionPersister)
        .GetProperty("HasWhere", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    public static void EnsureSupported(ICollectionPersister persister, string parentTypeName, string propertyName)
    {
        var collection = $"{parentTypeName}.{propertyName}";

        if (!persister.IsOneToMany)
            Refuse(collection, "it is not a one-to-many association (many-to-many and element collections keep their foreign key on a join table, which the child entity cannot be filtered by)");

        if (!persister.ElementType.IsEntityType)
            Refuse(collection, "its elements are values rather than entities, so they cannot be loaded by a separate entity query");

        if (persister.IsArray || persister.IsPrimitiveArray)
            Refuse(collection, "array collections are positional and cannot be rebuilt from an unordered child query");

        if (persister.HasIndex)
            Refuse(collection, "an indexed collection (list or map) stores its position in a column that the child query does not read, so the rebuilt collection would be misordered");

        if (persister.HasOrdering || persister.HasManyToManyOrdering)
            Refuse(collection, "the mapping declares an order-by that the child query does not apply, so the rebuilt collection would come back in database order");

        if (_hasWhereFragment(persister))
            Refuse(collection, "the mapping declares a where clause that the child query does not apply, so the rebuilt collection would contain rows the mapping excludes");
    }

    private static bool _hasWhereFragment(ICollectionPersister persister)
    {
        if (HasWhereProperty == null || persister is not AbstractCollectionPersister abstractPersister)
            return false;

        return HasWhereProperty.GetValue(abstractPersister) is true;
    }

    private static void Refuse(string collection, string reason)
    {
        throw new NotSupportedException(
            $"AsSplitQuery cannot split the fetch of '{collection}' because {reason}. " +
            "Fetch this collection without AsSplitQuery(), or load it in a query of its own.");
    }
}
