using System;
using NHibernate;

namespace NHibernate.Extensions.AsSplitQuery;

/// <summary>
/// Resolves the mapped class of an entity instance. A lazily loaded reference is an NHibernate
/// proxy whose <c>GetType()</c> is a generated subclass with no persister of its own, so every
/// place that keys on an entity's type has to go through here.
/// </summary>
internal static class EntityTypeResolver
{
    public static System.Type Resolve(object entity) => NHibernateUtil.GetClass(entity);
}
