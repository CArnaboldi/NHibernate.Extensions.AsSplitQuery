using System.Collections;
using FluentAssertions;

namespace NHibernate.Extensions.AsSplitQuery.Tests.Infrastructure;

/// <summary>
/// The oracle of the suite: a graph loaded by a split query must equal the same graph loaded by NHibernate's lazy
/// loading in a fresh session, bag duplicates included, and the roots must be those of the plain query, in order.
/// </summary>
public static class GraphOracle
{
    /// <summary>
    /// Runs <paramref name="split"/>, checks that walking <paramref name="paths"/> (dotted property paths such as
    /// <c>"Lines.Components.Parts"</c>) needs no further statement, and compares roots and graph with
    /// <paramref name="plain"/> loaded lazily. Returns the statements the split query took.
    /// </summary>
    public static long AssertSplitMatchesLazyLoad<T>(TestDatabase database, Func<ISession, IQueryable<T>> plain,
        Func<ISession, IReadOnlyList<T>> split, int? tenant, params string[] paths) where T : class
        => AssertSplitMatchesLazyLoadAsync(database, plain, s => Task.FromResult(split(s)), tenant, paths).GetAwaiter().GetResult();

    public static long AssertSplitMatchesLazyLoad<T>(TestDatabase database, Func<ISession, IQueryable<T>> plain,
        Func<ISession, IReadOnlyList<T>> split, params string[] paths) where T : class
        => AssertSplitMatchesLazyLoad(database, plain, split, null, paths);

    public static async Task<long> AssertSplitMatchesLazyLoadAsync<T>(TestDatabase database, Func<ISession, IQueryable<T>> plain,
        Func<ISession, Task<IReadOnlyList<T>>> split, int? tenant, params string[] paths) where T : class
    {
        using var splitSession = database.OpenSession(tenant);
        var beforeLoad = database.StatementCount;
        var loaded = await split(splitSession);
        var statements = database.StatementCount - beforeLoad;

        var beforeWalk = database.StatementCount;
        var actualGraph = Signatures(splitSession, loaded, strict: true, paths);
        (database.StatementCount - beforeWalk).Should().Be(0, "the split query must load every fetched path itself");

        using var lazySession = database.OpenSession(tenant);
        var expectedRoots = plain(lazySession).ToList();
        _keys(splitSession, loaded).Should().Equal(_keys(lazySession, expectedRoots), "the roots, in order, are those of the plain query");
        actualGraph.Should().Equal(Signatures(lazySession, expectedRoots, strict: false, paths));
        return statements;
    }

    /// <summary>
    /// One signature per root. In strict mode a collection or reference not yet loaded shows as <c>?</c>;
    /// otherwise it is loaded lazily first.
    /// </summary>
    public static List<string> Signatures<T>(ISession session, IEnumerable<T> roots, bool strict, params string[] paths)
        => roots.Select(root => string.Join(" | ", paths.Select(path => _sign(session, root, path.Split('.'), 0, strict)))).ToList();

    private static List<string> _keys<T>(ISession session, IEnumerable<T> roots) => roots.Select(r => r == null ? "null" : _key(session, r)).ToList();

    private static string _sign(ISession session, object? value, string[] segments, int index, bool strict)
    {
        if (value == null) return "null";
        if (!NHibernateUtil.IsInitialized(value))
        {
            if (strict) return "?";
            NHibernateUtil.Initialize(value);
        }
        if (index == segments.Length) return _key(session, value);

        var member = value.GetType().GetProperty(segments[index])!.GetValue(value);
        return $"{_key(session, value)}.{segments[index]}{_signMember(session, member, segments, index + 1, strict)}";
    }

    private static string _signMember(ISession session, object? member, string[] segments, int index, bool strict)
    {
        if (member is string or null) return "(" + _sign(session, member, segments, index, strict) + ")";
        if (!NHibernateUtil.IsInitialized(member))
        {
            if (strict) return "[?]";
            NHibernateUtil.Initialize(member);
        }
        if (member is IDictionary map)
        {
            var entries = map.Keys.Cast<object>().Select(k => $"{k}={_sign(session, map[k], segments, index, strict)}").Order();
            return "[" + string.Join(",", entries) + "]";
        }
        if (member is IEnumerable collection)
        {
            var elements = collection.Cast<object>().Select(e => _sign(session, e, segments, index, strict));
            // A mapped list's order (its index) is part of its content; a set's or a bag's is not.
            if (!member.GetType().Name.StartsWith("PersistentGenericList")) elements = elements.Order();
            return "[" + string.Join(",", elements) + "]";
        }
        return "(" + _sign(session, member, segments, index, strict) + ")";
    }

    private static string _key(ISession session, object value)
        => value is string || !session.Contains(value) ? value.ToString()! : session.GetIdentifier(value).ToString()!;
}
