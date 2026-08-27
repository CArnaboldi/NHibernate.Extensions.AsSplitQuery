namespace NHibernate.Extensions.AsSplitQuery.Tests;

using NHibernate;
using NHibernate.SqlCommand;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Records every statement NHibernate prepares, so a test can assert on how many round trips a
/// query costs and on whether a flush wrote anything it should not have.
/// </summary>
public class SqlCapturingInterceptor : EmptyInterceptor
{
    public List<string> Statements { get; } = new();

    public override SqlString OnPrepareStatement(SqlString sql)
    {
        Statements.Add(sql.ToString());
        return sql;
    }

    public IReadOnlyList<string> Writes => Statements
        .Where(s => s.StartsWith("insert", StringComparison.OrdinalIgnoreCase)
                 || s.StartsWith("update", StringComparison.OrdinalIgnoreCase)
                 || s.StartsWith("delete", StringComparison.OrdinalIgnoreCase))
        .ToList();

    public IReadOnlyList<string> Selects => Statements
        .Where(s => s.StartsWith("select", StringComparison.OrdinalIgnoreCase))
        .ToList();

    public void Clear() => Statements.Clear();
}
