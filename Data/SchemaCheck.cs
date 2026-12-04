using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace ClinicSystem.Data;

/// <summary>
/// Compares the tables and columns in the database with the ones the EF model expects.
/// Used at startup before migration history is rewritten, so a database created by an older
/// version of the app (e.g. int IDs instead of text IDs) is reported instead of being marked
/// as up to date.
/// </summary>
public static class SchemaCheck
{
    public static async Task<List<string>> FindMismatchesAsync(ClinicDbContext db)
    {
        var expected = new Dictionary<(string Schema, string Table, string Column), string>();
        foreach (var entityType in db.Model.GetEntityTypes().Where(e => e.GetViewName() is null))
        {
            var table = entityType.GetTableName();
            if (table is null) continue;
            var schema = entityType.GetSchema() ?? "dbo";
            var store = StoreObjectIdentifier.Table(table, entityType.GetSchema());
            foreach (var property in entityType.GetProperties())
            {
                var column = property.GetColumnName(store);
                var type = property.GetColumnType(store);
                if (column is null || type is null) continue;
                expected[(schema, table, column)] = BaseType(type);
            }
        }

        var actual = (await db.Database.SqlQueryRaw<DbColumn>("""
                SELECT TABLE_SCHEMA AS [Schema], TABLE_NAME AS [Table], COLUMN_NAME AS [Column], DATA_TYPE AS [Type]
                FROM INFORMATION_SCHEMA.COLUMNS
                """).ToListAsync())
            .ToDictionary(c => (c.Schema, c.Table, c.Column), c => c.Type.ToLowerInvariant());

        var problems = new List<string>();
        foreach (var ((schema, table, column), type) in expected.OrderBy(e => e.Key))
        {
            if (!actual.TryGetValue((schema, table, column), out var actualType))
                problems.Add($"{table}.{column} is missing");
            else if (actualType != type)
                problems.Add($"{table}.{column} is {actualType}, expected {type}");
        }
        return problems;
    }

    // "nvarchar(450)" -> "nvarchar", "decimal(10,2)" -> "decimal"
    private static string BaseType(string columnType)
    {
        var i = columnType.IndexOf('(');
        return (i < 0 ? columnType : columnType[..i]).Trim().ToLowerInvariant();
    }

    public sealed class DbColumn
    {
        public string Schema { get; set; } = "";
        public string Table { get; set; } = "";
        public string Column { get; set; } = "";
        public string Type { get; set; } = "";
    }
}
