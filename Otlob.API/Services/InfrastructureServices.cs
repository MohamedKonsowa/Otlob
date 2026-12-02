using Microsoft.AspNetCore.OutputCaching;

namespace Otlob.API.Services
{
    // Catalog GET responses are output-cached under this tag; evicting it makes the next request hit the database.
    public class OutputCacheCatalogCache(IOutputCacheStore store) : ICatalogCache
    {
        public const string PolicyName = "catalog";
        public const string Tag = "catalog";

        public async Task InvalidateAsync() => await store.EvictByTagAsync(Tag, CancellationToken.None);
    }

    // Product sold counts are part of catalog responses, so clear them after entity update requests change products.
    public class CatalogCacheOnEntityUpdates(ICatalogCache catalogCache) : IEntityUpdatesAppliedHandler
    {
        public async Task OnEntitiesUpdatedAsync(IReadOnlyCollection<string> entityNames, CancellationToken cancellationToken)
        {
            if (entityNames.Contains(nameof(Product)))
                await catalogCache.InvalidateAsync();
        }
    }

    // Saves uploads on the local disk; they're served under /uploads.
    public class LocalFileStorage(IOptions<StorageOptions> options, IWebHostEnvironment environment) : IFileStorage
    {
        private const string UrlPrefix = "uploads/";

        public string RootPath => Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.Value.UploadsPath));

        public async Task<string> SaveAsync(Stream content, string folder, string extension)
        {
            var safeFolder = string.Concat(folder.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_'));
            var fileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
            var directory = Path.Combine(RootPath, safeFolder);
            Directory.CreateDirectory(directory);

            await using (var file = File.Create(Path.Combine(directory, fileName)))
                await content.CopyToAsync(file);

            return $"{UrlPrefix}{safeFolder}/{fileName}";
        }

        public Task DeleteAsync(string relativePath)
        {
            if (!relativePath.StartsWith(UrlPrefix, StringComparison.Ordinal))
                return Task.CompletedTask;

            var fullPath = Path.GetFullPath(Path.Combine(RootPath, relativePath[UrlPrefix.Length..]));

            // Never delete anything outside the uploads folder.
            if (fullPath.StartsWith(RootPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath))
                File.Delete(fullPath);

            return Task.CompletedTask;
        }
    }
}
