namespace Otlob.Core
{
    public interface IGenericRepository<T> where T : BaseEntity
    {
        Task<T?> GetById(int id);
        Task<IReadOnlyList<T>> GetAll();
        Task Add(T entity);
        void Update(T entity);
        void Delete(T entity);
        Task<T?> GetAnyByPredicate(Expression<Func<T, bool>> predicate);
        Task<T?> GetAnyByPredicateWithCustomIncludes(Expression<Func<T, bool>> predicate, string customIncludes);
        Task<T?> GetAnyByPredicateWithAllIncludes(Expression<Func<T, bool>> predicate, int maxLevel);

        // Specification-based queries
        Task<IReadOnlyList<T>> GetAllWithSpecAsync(ISpecification<T> spec);
        Task<T?> GetEntityWithSpecAsync(ISpecification<T> spec);
        Task<int> CountAsync(ISpecification<T> spec);
    }
}
