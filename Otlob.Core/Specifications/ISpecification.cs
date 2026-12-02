namespace Otlob.Core.Specifications
{
    // Describes a query (filter, includes, sorting, paging) that the repository turns into an EF Core query.
    public interface ISpecification<T> where T : BaseEntity
    {
        Expression<Func<T, bool>>? Criteria { get; }
        List<Expression<Func<T, object>>> Includes { get; }

        // Dotted paths for nested includes, e.g. "Product.Brand".
        List<string> IncludeStrings { get; }

        Expression<Func<T, object>>? OrderBy { get; }
        Expression<Func<T, object>>? OrderByDescending { get; }

        // Tie-breaker applied after OrderBy/OrderByDescending so paging is stable.
        Expression<Func<T, object>>? ThenBy { get; }

        int Skip { get; }
        int Take { get; }
        bool IsPagingEnabled { get; }
    }
}
