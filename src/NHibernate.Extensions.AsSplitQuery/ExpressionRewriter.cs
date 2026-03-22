using System.Linq.Expressions;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Handles expression tree manipulation for removing fetch operations.
/// </summary>
internal class ExpressionRewriter
{
    /// <summary>
    /// Removes all fetch operations from the expression tree.
    /// </summary>
    public Expression StripFetchOperations(Expression expression)
    {
        var visitor = new FetchStrippingVisitor();
        return visitor.Visit(expression);
    }

    private class FetchStrippingVisitor : ExpressionVisitor
    {
        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (FetchMethodHelper.IsFetchMethod(node.Method))
                return Visit(node.Arguments[0]);

            return base.VisitMethodCall(node);
        }
    }
}
