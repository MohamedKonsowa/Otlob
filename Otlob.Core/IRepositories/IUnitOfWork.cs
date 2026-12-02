namespace Otlob.Core.IRepositories
{
    public interface IUnitOfWork : IAsyncDisposable
    {
        IGenericRepository<T> Repository<T>() where T : BaseEntity;

        Task<int> SaveChangesAsync();

        // Everything saved through this unit of work (and the inventory/coupon repositories, which share its
        // database connection) is rolled back unless CommitAsync is called before the transaction is disposed.
        Task<IUnitOfWorkTransaction> BeginTransactionAsync();
    }

    public interface IUnitOfWorkTransaction : IAsyncDisposable
    {
        Task CommitAsync();
    }
}
