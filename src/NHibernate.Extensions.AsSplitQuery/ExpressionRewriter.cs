using System.Linq;
using System.Linq.Expressions;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Rewrites the query expression so that only the fetches worth splitting are removed.
/// </summary>
internal class ExpressionRewriter
{
    /// <summary>
    /// Removes collection fetches (FetchMany/ThenFetchMany) from the expression tree.
    /// Reference fetches (Fetch/ThenFetch on a many-to-one) are left in place: a single-valued
    /// join multiplies no rows, so splitting it would cost an extra round trip for nothing.
    /// A reference fetch that hangs off a removed collection fetch has lost its receiver and is
    /// removed with it; the collection it belongs to is loaded lazily instead.
    /// </summary>
    public Expression StripCollectionFetches(Expression expression)
    {
        return new FetchStrippingVisitor().Visit(expression);
    }

    private class FetchStrippingVisitor : ExpressionVisitor
    {
        private bool _sourceWasStripped;

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (!FetchMethodHelper.IsFetchMethod(node.Method))
            {
                var rebuilt = base.VisitMethodCall(node);
                _sourceWasStripped = false;
                return rebuilt;
            }

            var source = Visit(node.Arguments[0]);
            var mustStrip = FetchMethodHelper.IsCollectionFetch(node.Method) || _sourceWasStripped;

            if (mustStrip)
            {
                _sourceWasStripped = true;
                return source;
            }

            _sourceWasStripped = false;
            return node.Update(node.Object, new[] { source }.Concat(node.Arguments.Skip(1)));
        }
    }
}
