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
}
