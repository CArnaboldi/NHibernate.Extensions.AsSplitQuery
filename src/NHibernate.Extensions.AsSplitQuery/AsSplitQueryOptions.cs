using System;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Global tuning knobs for split query execution.
/// </summary>
public static class AsSplitQueryOptions
{
    private static int _parentIdBatchSize = 500;

    /// <summary>
    /// Maximum number of parent identifiers placed in a single child query's <c>IN</c> clause.
    /// Larger root result sets are loaded with one child query per batch.
    /// </summary>
    /// <remarks>
    /// The default of 500 keeps every generated statement inside the limits of the common
    /// databases — SQL Server allows 2100 parameters per command, Oracle 1000 items per
    /// <c>IN</c> list — and keeps the number of distinct statement shapes small enough that the
    /// server's plan cache is not flooded with one plan per result-set size.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public static int ParentIdBatchSize
    {
        get => _parentIdBatchSize;
        set
        {
            if (value < 1)
                throw new ArgumentOutOfRangeException(nameof(value), value, "The parent id batch size must be at least 1.");

            _parentIdBatchSize = value;
        }
    }
}
