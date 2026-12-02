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
    /// True for a collection below the roots that may hold duplicates (a bag or a list). Its owner can be reached
    /// more than once from the roots, and a fetch through such a path adds the collection's elements once per path:
    /// it is loaded by querying the owners themselves. Sets and maps cannot hold duplicates, so they are fetched
    /// along the path.
    /// </summary>
    public bool RequiresOwnerQuery => IsCollection && Parent != null && !_isSetOrMap(_memberType());

    private System.Type _memberType() => Member is PropertyInfo property ? property.PropertyType : ((FieldInfo)Member).FieldType;

    private static bool _isSetOrMap(System.Type type)
        => _isOrImplements(type, typeof(ISet<>)) || _isOrImplements(type, typeof(IDictionary<,>));

    private static bool _isOrImplements(System.Type type, System.Type genericInterface)
        => type.GetInterfaces().Append(type).Any(t => t.IsGenericType && t.GetGenericTypeDefinition() == genericInterface);
}
