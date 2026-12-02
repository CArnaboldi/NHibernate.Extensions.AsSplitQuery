namespace NHibernate.Extensions.AsSplitQuery.Tests.Infrastructure;

// Test model: every collection kind the library must load (set, bag, list, many-to-many, idbag, element bag, map),
// three levels deep, owners shared between roots, a composite key and a class filter; a self-referencing tree, a
// hierarchy whose collection is declared on the base class, and a composite-key owner below the roots.

public class Customer
{
    public virtual int Id { get; set; }
    public virtual string Name { get; set; } = "";
    public virtual IList<Contact> Contacts { get; set; } = new List<Contact>();
    public virtual ISet<Tag> Interests { get; set; } = new HashSet<Tag>();
}

public class Contact
{
    public virtual int Id { get; set; }
    public virtual string Mail { get; set; } = "";
    public virtual Customer? Customer { get; set; }
}

public class Product
{
    public virtual int Id { get; set; }
    public virtual string Name { get; set; } = "";
    public virtual ISet<Tag> Tags { get; set; } = new HashSet<Tag>();
}

public class Tag
{
    public virtual int Id { get; set; }
    public virtual string Name { get; set; } = "";
    public virtual ISet<TagAlias> Aliases { get; set; } = new HashSet<TagAlias>();
}

public class TagAlias
{
    public virtual int Id { get; set; }
    public virtual string Text { get; set; } = "";
    public virtual Tag? Tag { get; set; }
}

public class Order
{
    public virtual int Id { get; set; }
    public virtual string Code { get; set; } = "";
    public virtual DateTime OrderDate { get; set; }
    public virtual int TenantId { get; set; }
    public virtual Customer? Customer { get; set; }
    public virtual ISet<OrderLine> Lines { get; set; } = new HashSet<OrderLine>();
    public virtual IList<OrderNote> Notes { get; set; } = new List<OrderNote>();
    public virtual ISet<Tag> Tags { get; set; } = new HashSet<Tag>();
    public virtual IList<Step> Steps { get; set; } = new List<Step>();
    public virtual IList<Shipment> Shipments { get; set; } = new List<Shipment>();
    public virtual IList<string> Labels { get; set; } = new List<string>();
    public virtual IList<Tag> Watchers { get; set; } = new List<Tag>();
    public virtual IDictionary<string, string> Attributes { get; set; } = new Dictionary<string, string>();
}

public class OrderLine
{
    public virtual int Id { get; set; }
    public virtual int Qty { get; set; }
    public virtual int TenantId { get; set; }
    public virtual Order? Order { get; set; }
    public virtual Product? Product { get; set; }
    public virtual ISet<Component> Components { get; set; } = new HashSet<Component>();
    public virtual IList<Discount> Discounts { get; set; } = new List<Discount>();
}

public class Component
{
    public virtual int Id { get; set; }
    public virtual string Code { get; set; } = "";
    public virtual OrderLine? Line { get; set; }
    public virtual IList<Part> Parts { get; set; } = new List<Part>();
}

public class Part
{
    public virtual int Id { get; set; }
    public virtual string Code { get; set; } = "";
    public virtual Component? Component { get; set; }
}

public class Discount
{
    public virtual int Id { get; set; }
    public virtual int Pct { get; set; }
    public virtual OrderLine? Line { get; set; }
}

public class OrderNote
{
    public virtual int Id { get; set; }
    public virtual string Text { get; set; } = "";
    public virtual Order? Order { get; set; }
}

public class Step
{
    public virtual int Id { get; set; }
    public virtual string Name { get; set; } = "";
}

public class Shipment
{
    public virtual int Id { get; set; }
    public virtual string Code { get; set; } = "";
    public virtual Order? Order { get; set; }
    public virtual ISet<Package> Packages { get; set; } = new HashSet<Package>();
}

public class Package
{
    public virtual int Id { get; set; }
    public virtual string Code { get; set; } = "";
    public virtual Shipment? Shipment { get; set; }
}

public class Pair
{
    public virtual int A { get; set; }
    public virtual int B { get; set; }
    public virtual string Name { get; set; } = "";
    public virtual IList<PairItem> Items { get; set; } = new List<PairItem>();

    public override bool Equals(object? obj) => obj is Pair other && other.A == A && other.B == B;
    public override int GetHashCode() => HashCode.Combine(A, B);
    public override string ToString() => $"{A}/{B}";
}

public class PairItem
{
    public virtual int Id { get; set; }
    public virtual int PairA { get; set; }
    public virtual int PairB { get; set; }
}

/// <summary>Reaches a composite-key owner through a reference.</summary>
public class PairHolder
{
    public virtual int Id { get; set; }
    public virtual Pair? Pair { get; set; }
}

/// <summary>A tree: both the set and the bag of children point back to the same entity type.</summary>
public class Category
{
    public virtual int Id { get; set; }
    public virtual string Name { get; set; } = "";
    public virtual Category? Parent { get; set; }
    public virtual ISet<Category> Children { get; set; } = new HashSet<Category>();
    public virtual IList<Category> ChildrenBag { get; set; } = new List<Category>();
}

/// <summary>Base of a hierarchy mapped to one table; its collection is declared here, for every subclass.</summary>
public abstract class Document
{
    public virtual int Id { get; set; }
    public virtual string Title { get; set; } = "";
    public virtual ISet<Attachment> Attachments { get; set; } = new HashSet<Attachment>();
}

public class Binder : Document
{
    public virtual IList<Sheet> Sheets { get; set; } = new List<Sheet>();
}

public class Sheet : Document
{
    public virtual Binder? Binder { get; set; }
}

public class Attachment
{
    public virtual int Id { get; set; }
    public virtual string Name { get; set; } = "";
    public virtual Document? Document { get; set; }
}
