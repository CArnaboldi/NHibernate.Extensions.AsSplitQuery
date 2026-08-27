namespace NHibernate.Extensions.AsSplitQuery.Tests;

using FluentAssertions;
using NHibernate;
using NHibernate.Cfg;
using NHibernate.Dialect;
using NHibernate.Driver;
using NHibernate.Linq;
using NHibernate.Mapping.ByCode;
using NHibernate.Tool.hbm2ddl;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Linq;

public class UnidirectionalParent
{
    public virtual int Id { get; set; }
    public virtual IList<UnidirectionalChild> Children { get; set; } = new List<UnidirectionalChild>();
}

public class UnidirectionalChild
{
    public virtual int Id { get; set; }
    public virtual string Label { get; set; } = string.Empty;
}

public class OrderedParent
{
    public virtual int Id { get; set; }
    public virtual ISet<OrderedChild> Children { get; set; } = new HashSet<OrderedChild>();
}

public class OrderedChild
{
    public virtual int Id { get; set; }
    public virtual string Label { get; set; } = string.Empty;
    public virtual OrderedParent Parent { get; set; } = null!;
}

public class TagOwner
{
    public virtual int Id { get; set; }
    public virtual ISet<Tag> Tags { get; set; } = new HashSet<Tag>();
}

public class Tag
{
    public virtual int Id { get; set; }
    public virtual string Name { get; set; } = string.Empty;
}

/// <summary>
/// A split query reloads a collection with a plain child query, which carries none of the mapping's
/// own restrictions. For the mappings where that would change the result, the library must refuse
/// loudly rather than hand back a collection that merely looks right.
/// </summary>
public class UnsupportedMappingTests : IDisposable
{
    private readonly ISessionFactory _sessionFactory;
    private readonly SQLiteConnection _connection;

    public UnsupportedMappingTests()
    {
        _connection = new SQLiteConnection("Data Source=:memory:;Version=3;");
        _connection.Open();
        TestConnectionProvider.CurrentConnection = _connection;

        var configuration = new Configuration();
        configuration.DataBaseIntegration(db =>
        {
            db.Dialect<SQLiteDialect>();
            db.Driver<SQLite20Driver>();
            db.ConnectionProvider<TestConnectionProvider>();
        });

        var mapper = new ModelMapper();

        mapper.Class<UnidirectionalParent>(map =>
        {
            map.Id(x => x.Id, m => m.Generator(Generators.Native));
            map.Bag(x => x.Children, c => c.Key(k => k.Column("ParentId")), r => r.OneToMany());
        });
        mapper.Class<UnidirectionalChild>(map =>
        {
            map.Id(x => x.Id, m => m.Generator(Generators.Native));
            map.Property(x => x.Label);
        });

        mapper.Class<OrderedParent>(map =>
        {
            map.Id(x => x.Id, m => m.Generator(Generators.Native));
            map.Set(x => x.Children,
                c =>
                {
                    c.Key(k => k.Column("ParentId"));
                    c.Inverse(true);
                    c.OrderBy(child => child.Label);
                },
                r => r.OneToMany());
        });
        mapper.Class<OrderedChild>(map =>
        {
            map.Id(x => x.Id, m => m.Generator(Generators.Native));
            map.Property(x => x.Label);
            map.ManyToOne(x => x.Parent, m => m.Column("ParentId"));
        });

        mapper.Class<TagOwner>(map =>
        {
            map.Id(x => x.Id, m => m.Generator(Generators.Native));
            map.Set(x => x.Tags,
                c =>
                {
                    c.Table("OwnerTags");
                    c.Key(k => k.Column("OwnerId"));
                },
                r => r.ManyToMany(m => m.Column("TagId")));
        });
        mapper.Class<Tag>(map =>
        {
            map.Id(x => x.Id, m => m.Generator(Generators.Native));
            map.Property(x => x.Name);
        });

        configuration.AddMapping(mapper.CompileMappingForAllExplicitlyAddedEntities());
        _sessionFactory = configuration.BuildSessionFactory();

        using var session = _sessionFactory.OpenSession();
        new SchemaExport(configuration).Execute(false, true, false, _connection, null);
    }

    [Fact]
    public void UnidirectionalCollection_IsRefusedWithAnActionableMessage()
    {
        using var session = _sessionFactory.OpenSession();

        var query = () => session.Query<UnidirectionalParent>()
            .FetchMany(p => p.Children)
            .AsSplitQuery()
            .ToList();

        query.Should().Throw<NotSupportedException>()
            .WithMessage("*no mapped reference back to*bidirectional*");
    }

    [Fact]
    public void OrderedCollection_IsRefusedRatherThanReturnedUnordered()
    {
        using var session = _sessionFactory.OpenSession();

        var query = () => session.Query<OrderedParent>()
            .FetchMany(p => p.Children)
            .AsSplitQuery()
            .ToList();

        query.Should().Throw<NotSupportedException>()
            .WithMessage("*order-by*");
    }

    [Fact]
    public void ManyToManyCollection_IsRefused()
    {
        using var session = _sessionFactory.OpenSession();

        var query = () => session.Query<TagOwner>()
            .FetchMany(o => o.Tags)
            .AsSplitQuery()
            .ToList();

        query.Should().Throw<NotSupportedException>()
            .WithMessage("*not a one-to-many association*");
    }

    [Fact]
    public void SupportedUnorderedBag_StillWorks()
    {
        using (var session = _sessionFactory.OpenSession())
        using (var transaction = session.BeginTransaction())
        {
            var parent = new OrderedParent();
            parent.Children.Add(new OrderedChild { Label = "b", Parent = parent });
            parent.Children.Add(new OrderedChild { Label = "a", Parent = parent });
            session.Save(parent);
            foreach (var child in parent.Children)
                session.Save(child);
            transaction.Commit();
        }

        using var querySession = _sessionFactory.OpenSession();
        var parents = querySession.Query<OrderedParent>().ToList();

        parents.Should().ContainSingle("the guard must not stop a query that does not use AsSplitQuery");
    }

    public void Dispose()
    {
        _sessionFactory?.Dispose();
        _connection?.Close();
        _connection?.Dispose();
        GC.SuppressFinalize(this);
    }
}
