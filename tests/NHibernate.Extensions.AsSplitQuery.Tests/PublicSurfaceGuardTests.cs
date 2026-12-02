using FluentAssertions;

namespace NHibernate.Extensions.AsSplitQuery.Tests;

/// <summary>
/// The library uses only NHibernate's public API: no implementation namespaces, no reflection on members by name.
/// A source scan, because a violation compiles and passes every other test until NHibernate changes. It catches the
/// usual spellings, not every way around them: the review of a change still has to look.
/// </summary>
public class PublicSurfaceGuardTests
{
    private static readonly string[] _forbidden =
    {
        "NHibernate.Impl", "NHibernate.Persister", "NHibernate.Engine", "NHibernate.Collection", "BindingFlags",
        "GetField(", "GetProperty(", "GetMethod(", "GetMember(", "GetFields(", "GetProperties(", "GetMethods(",
        "GetMembers(", "GetRuntime", "InvokeMember", "Type.GetType(", "dynamic ",
    };

    [Fact]
    public void SourceUsesOnlyPublicNHibernateApi()
    {
        var violations = Directory.EnumerateFiles(_librarySourceFolder(), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .SelectMany(file => File.ReadLines(file).Select((line, index) => (file, line, number: index + 1)))
            .Where(entry => _forbidden.Any(entry.line.Contains))
            .Select(entry => $"{Path.GetFileName(entry.file)}:{entry.number}: {entry.line.Trim()}");

        violations.Should().BeEmpty();
    }

    private static string _librarySourceFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "src", "NHibernate.Extensions.AsSplitQuery")))
            folder = folder.Parent;
        return Path.Combine(folder!.FullName, "src", "NHibernate.Extensions.AsSplitQuery");
    }
}
