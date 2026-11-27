using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Catalog;

internal static class CatalogDbErrors
{
    private const string UniqueViolation = "23505";
    private const string ForeignKeyViolation = "23503";

    public static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is DbException { SqlState: UniqueViolation };

    public static bool IsForeignKeyViolation(DbUpdateException ex) =>
        ex.InnerException is DbException { SqlState: ForeignKeyViolation };
}
