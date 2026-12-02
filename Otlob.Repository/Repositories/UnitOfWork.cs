using Microsoft.EntityFrameworkCore.Storage;

namespace Otlob.Repository.Repositories
{
    public class UnitOfWork : IUnitOfWork
    {
        private readonly AppDbContext _appDbContext;
        private readonly Hashtable _repositories = [];

        public UnitOfWork(AppDbContext appDbContext)
        {
            _appDbContext = appDbContext;
        }

        public IGenericRepository<T> Repository<T>() where T : BaseEntity
        {
            var type = typeof(T).Name;
            if (!_repositories.ContainsKey(type))
            {
                var repository = new GenericRepository<T>(_appDbContext);
                _repositories.Add(type, repository);
            }

            return (IGenericRepository<T>)_repositories[type]!;
        }

        public async Task<int> SaveChangesAsync()
            => await _appDbContext.SaveChangesAsync();

        public async Task<IUnitOfWorkTransaction> BeginTransactionAsync()
            => new Transaction(await _appDbContext.Database.BeginTransactionAsync());

        public async ValueTask DisposeAsync()
            => await _appDbContext.DisposeAsync();

        private sealed class Transaction(IDbContextTransaction transaction) : IUnitOfWorkTransaction
        {
            public Task CommitAsync() => transaction.CommitAsync();

            // Disposing an uncommitted EF transaction rolls it back.
            public ValueTask DisposeAsync() => transaction.DisposeAsync();
        }
    }
}
