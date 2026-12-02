using System.Linq.Expressions;
using System.Reflection;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// One fetched property of the query: a reference or a collection, with the selector the caller wrote. Fetch chains
/// that go through the same property share its node, so a collection fetched by three chains is loaded once.
/// </summary>
internal sealed class FetchNode
{
    public FetchNode(LambdaExpression selector, MemberInfo member, bool isCollection, System.Type relatedType, FetchNode? parent)
    {
        Selector = selector;
        Member = member;
        IsCollection = isCollection;
        RelatedType = relatedType;
        Parent = parent;
    }

    /// <summary>The caller's selector, such as <c>o => o.Lines</c>.</summary>
    public LambdaExpression Selector { get; }

    public MemberInfo Member { get; }

    public bool IsCollection { get; }

    /// <summary>The entity that owns the property: the root type for a node without parent.</summary>
    public System.Type OwnerType => Selector.Parameters[0].Type;

    /// <summary>The referenced type, or the element type of a collection.</summary>
    public System.Type RelatedType { get; }

    public FetchNode? Parent { get; }

    public List<FetchNode> Children { get; } = new();

    /// <summary>
    /// True for every collection below the roots: it is loaded by querying its owners as entities, with the path
    /// from the roots as a subquery filter, never by a fetch written after the path. Such a fetch gives a bag or a
    /// list its elements once per path reaching the owner, and NHibernate may attach it to another step of the path
    /// whose type matches the property (a tree, a class hierarchy, a map under a reference) and then drop it.
    /// </summary>
    public bool RequiresOwnerQuery => IsCollection && Parent != null;
}
