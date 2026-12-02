namespace Otlob.Repository.Repositories
{
    internal static class SpecificationEvaluator<T> where T : BaseEntity
    {
        public static IQueryable<T> GetQuery(IQueryable<T> inputQuery, ISpecification<T> spec)
        {
            var query = inputQuery;

            if (spec.Criteria is not null)
                query = query.Where(spec.Criteria);

            IOrderedQueryable<T>? ordered = null;
            if (spec.OrderBy is not null)
                ordered = query.OrderBy(spec.OrderBy);
            else if (spec.OrderByDescending is not null)
                ordered = query.OrderByDescending(spec.OrderByDescending);

            if (ordered is not null)
                query = spec.ThenBy is not null ? ordered.ThenBy(spec.ThenBy) : ordered;
            else if (spec.IsPagingEnabled && spec.ThenBy is not null)
                query = query.OrderBy(spec.ThenBy);

            if (spec.IsPagingEnabled)
                query = query.Skip(spec.Skip).Take(spec.Take);

            query = spec.Includes.Aggregate(query, (current, include) => current.Include(include));
            query = spec.IncludeStrings.Aggregate(query, (current, include) => current.Include(include));

            // Collection includes with paging: split queries avoid row explosion and keep Skip/Take correct.
            if (spec.Includes.Count + spec.IncludeStrings.Count > 1)
                query = query.AsSplitQuery();

            return query;
        }
    }
}
