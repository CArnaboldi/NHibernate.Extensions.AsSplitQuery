namespace NHibernate.Extensions.AsSplitQuery.Models;

using System;
using System.Reflection;

/// <summary>
/// Represents a fetch path in the query expression tree.
/// Contains information about the parent-child relationship and how to load the data.
/// </summary>
internal class FetchPath
{
    /// <summary>
    /// Indicates if this fetch path loads a collection (true) or a single reference (false).
    /// Only collection paths are split into a separate query.
    /// </summary>
    public bool IsCollection { get; set; }

    /// <summary>
    /// The type of the parent entity that declares the fetched property.
    /// </summary>
    public required Type ParentEntityType { get; set; }

    /// <summary>
    /// The type of the child entity being fetched.
    /// </summary>
    public required Type ChildEntityType { get; set; }

    /// <summary>
    /// The property on the parent entity that holds the collection or reference.
    /// </summary>
    public required PropertyInfo FetchedProperty { get; set; }

    /// <summary>
    /// The property on the child entity that references back to the parent (foreign key).
    /// Set for collection paths only; a reference path is resolved by the root query itself.
    /// </summary>
    public PropertyInfo? BackReferenceProperty { get; set; }

    /// <summary>
    /// The parent fetch path if this is a nested fetch (ThenFetch).
    /// Null for root-level fetches.
    /// </summary>
    public FetchPath? ParentPath { get; set; }

    /// <summary>
    /// The depth level of this fetch path in the hierarchy.
    /// 0 for root-level fetches, incremented for each ThenFetch.
    /// </summary>
    public int Depth { get; set; }

    /// <summary>
    /// The NHibernate collection role, e.g. <c>My.Namespace.Order.Items</c>.
    /// </summary>
    public string RoleName => $"{ParentEntityType.FullName}.{FetchedProperty.Name}";
}
