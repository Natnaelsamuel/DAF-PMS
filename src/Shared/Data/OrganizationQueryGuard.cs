using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DafPms.Shared.Data;

// Filter suppression bypasses read isolation. Bulk updates bypass SaveChanges and its owner checks.
internal sealed class OrganizationQueryGuard : ExpressionVisitor, IQueryExpressionInterceptor
{
    internal static readonly OrganizationQueryGuard Instance = new();

    public Expression QueryCompilationStarting(Expression queryExpression, QueryExpressionEventData eventData) =>
        Visit(queryExpression);

    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        if (node.Method.DeclaringType == typeof(EntityFrameworkQueryableExtensions)
            && node.Method.Name is nameof(EntityFrameworkQueryableExtensions.IgnoreQueryFilters)
                or nameof(EntityFrameworkQueryableExtensions.ExecuteUpdate)
                or nameof(EntityFrameworkQueryableExtensions.ExecuteUpdateAsync))
        {
            throw new InvalidOperationException($"{node.Method.Name} bypasses organization isolation checks.");
        }

        return base.VisitMethodCall(node);
    }
}
