using System.Data.Common;

namespace NHibernate.Extensions.AsSplitQuery.Tests.Infrastructure;

/// <summary>
/// Deterministic synthetic data, inserted with multi-row INSERT statements valid on SQLite and SQL Server.
/// Shapes that break naive split loading are there on purpose: customers shared by many orders, orders without a
/// customer, duplicate values in bags, lines of another tenant under some orders.
/// </summary>
public static class TestData
{
    public const int Orders = 1600;
    public const int Customers = 50;
    public const int Pairs = 10;
    public const int Categories = 60;
    public const int Binders = 20;
    public static readonly DateTime BaseDate = new(2026, 1, 1);

    /// <summary>Orders whose lines alternate between their own tenant and tenant 2.</summary>
    public static bool HasLinesOfAnotherTenant(int orderId) => orderId % 50 == 1;

    public static int TenantOf(int orderId) => orderId % 10 == 0 ? 2 : 1;

    public static void Seed(DbConnection connection)
    {
        var rows = new Dictionary<string, List<string>>();
        void add(string table, string values)
        {
            if (!rows.TryGetValue(table, out var list)) rows[table] = list = new List<string>();
            list.Add(values);
        }

        var random = new Random(42);
        int contactId = 0, aliasId = 0;
        for (var c = 1; c <= Customers; c++)
        {
            add("TCustomer(Id,Name)", $"({c},'C{c}')");
            for (var k = random.Next(0, 4); k > 0; k--) add("TContact(Id,Mail,CustomerId)", $"({++contactId},'m{contactId}',{c})");
        }
        for (var p = 1; p <= 100; p++) add("TProduct(Id,Name)", $"({p},'P{p}')");
        for (var t = 1; t <= 20; t++)
        {
            add("TTag(Id,Name)", $"({t},'T{t}')");
            for (var k = random.Next(0, 4); k > 0; k--) add("TTagAlias(Id,Text,TagId)", $"({++aliasId},'a{aliasId}',{t})");
        }
        // The entities added after the first model draw from a generator of their own: the orders stay as they were.
        var extra = new Random(7);
        for (var c = 1; c <= Customers; c++)
            foreach (var t in Enumerable.Range(1, 20).OrderBy(_ => extra.Next()).Take(extra.Next(0, 4)))
                add("TCustomerTag(CustomerId,TagId)", $"({c},{t})");
        for (var p = 1; p <= 100; p++)
            foreach (var t in Enumerable.Range(1, 20).OrderBy(_ => extra.Next()).Take(extra.Next(0, 3)))
                add("TProductTag(ProductId,TagId)", $"({p},{t})");
        for (var i = 1; i <= Pairs; i++)
        {
            add("TPair(A,B,Name)", $"({i},{i * 10},'PR{i}')");
            for (var k = 1; k <= 3; k++) add("TPairItem(Id,PairA,PairB)", $"({i * 100 + k},{i},{i * 10})");
        }
        // Every pair is held by three holders; every seventh holder holds none.
        for (var h = 1; h <= 3 * Pairs; h++)
        {
            var pair = 1 + h % Pairs;
            add("TPairHolder(Id,PairA,PairB)", h % 7 == 0 ? $"({h},NULL,NULL)" : $"({h},{pair},{pair * 10})");
        }
        _seedCategories(add);
        _seedDocuments(add, extra);

        int lineId = 0, componentId = 0, partId = 0, discountId = 0, noteId = 0, stepId = 0, shipmentId = 0,
            packageId = 0, watcherId = 0;
        for (var o = 1; o <= Orders; o++)
        {
            var tenant = TenantOf(o);
            var code = o % 20 == 7 ? $"XYZ{o}" : $"ORD{o}";
            var date = BaseDate.AddDays(o % 97).ToString("yyyy-MM-dd HH:mm:ss");
            var customer = o % 7 == 0 ? "NULL" : (1 + o % Customers).ToString();
            add("TOrder(Id,Code,OrderDate,TenantId,CustomerId)", $"({o},'{code}','{date}',{tenant},{customer})");

            var lineCount = HasLinesOfAnotherTenant(o) ? 6 : random.Next(0, 9);
            for (var l = 0; l < lineCount; l++)
            {
                lineId++;
                var lineTenant = HasLinesOfAnotherTenant(o) && l % 2 == 1 ? 2 : tenant;
                add("TOrderLine(Id,Qty,TenantId,OrderId,ProductId)", $"({lineId},{random.Next(1, 10)},{lineTenant},{o},{1 + random.Next(100)})");
                for (var k = random.Next(0, 7); k > 0; k--)
                {
                    add("TComponent(Id,Code,LineId)", $"({++componentId},'K{componentId}',{lineId})");
                    for (var q = random.Next(0, 3); q > 0; q--) add("TPart(Id,Code,ComponentId)", $"({++partId},'R{partId}',{componentId})");
                }
                for (var d = random.Next(0, 4); d > 0; d--) add("TDiscount(Id,Pct,LineId)", $"({++discountId},{random.Next(1, 50)},{lineId})");
            }
            for (var n = random.Next(0, 5); n > 0; n--) add("TNote(Id,Text,OrderId)", $"({++noteId},'N{noteId}',{o})");
            foreach (var t in Enumerable.Range(1, 20).OrderBy(_ => random.Next()).Take(random.Next(0, 4)))
                add("TOrderTag(OrderId,TagId)", $"({o},{t})");
            var stepCount = random.Next(0, 5);
            for (var s = 0; s < stepCount; s++) add("TStep(Id,Name,OrderId,Pos)", $"({++stepId},'S{stepId}',{o},{s})");
            for (var h = random.Next(0, 4); h > 0; h--)
            {
                add("TShipment(Id,Code,OrderId)", $"({++shipmentId},'H{shipmentId}',{o})");
                for (var p = random.Next(0, 5); p > 0; p--) add("TPackage(Id,Code,ShipmentId)", $"({++packageId},'G{packageId}',{shipmentId})");
            }
            // Value bags and idbags allow duplicates: some are needed to see that none is lost or added.
            for (var b = random.Next(0, 4); b > 0; b--) add("TOrderLabel(OrderId,Label)", $"({o},'L{random.Next(0, 3)}')");
            for (var w = random.Next(0, 3); w > 0; w--) add("TOrderWatcher(Id,OrderId,TagId)", $"({++watcherId},{o},{1 + random.Next(3)})");
            for (var a = random.Next(0, 3); a > 0; a--) add("TOrderAttribute(OrderId,AttrKey,AttrValue)", $"({o},'k{a}','v{random.Next(100)}')");
        }

        using var transaction = connection.BeginTransaction();
        foreach (var (table, values) in rows)
        foreach (var chunk in values.Chunk(500))
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"INSERT INTO {table} VALUES {string.Join(",", chunk)}";
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    // A tree four levels deep: categories 1-6 are the tops, every other one hangs under Id / 3.
    private static void _seedCategories(Action<string, string> add)
    {
        for (var c = 1; c <= Categories; c++)
            add("TCategory(Id,Name,ParentId)", $"({c},'Y{c}',{(c <= 6 ? "NULL" : (c / 3).ToString())})");
    }

    // Binders 1-20, then their sheets; attachments on binders and sheets alike.
    private static void _seedDocuments(Action<string, string> add, Random random)
    {
        var documentId = Binders;
        var attachmentId = 0;
        void attach(int document)
        {
            for (var a = random.Next(0, 4); a > 0; a--) add("TAttachment(Id,Name,DocumentId)", $"({++attachmentId},'A{attachmentId}',{document})");
        }

        for (var b = 1; b <= Binders; b++)
        {
            add("TDocument(Id,Kind,Title,BinderId)", $"({b},'B','D{b}',NULL)");
            attach(b);
            for (var s = random.Next(0, 5); s > 0; s--)
            {
                add("TDocument(Id,Kind,Title,BinderId)", $"({++documentId},'S','D{documentId}',{b})");
                attach(documentId);
            }
        }
    }
}
