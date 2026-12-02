namespace Otlob.Core.IServices
{
    // Clears cached catalog responses after anything that changes what the catalog shows (products, stock, reviews).
    public interface ICatalogCache
    {
        Task InvalidateAsync();
    }

    public interface IEmailService
    {
        Task SendAsync(string to, string subject, string htmlBody);
    }

    // Where uploaded files are kept. The local implementation writes to disk and serves them under /uploads.
    public interface IFileStorage
    {
        // Saves the file and returns its path relative to the API (e.g. "uploads/products/abc.webp").
        Task<string> SaveAsync(Stream content, string folder, string extension);

        // Deletes a file previously returned by SaveAsync. Ignores paths it doesn't own.
        Task DeleteAsync(string relativePath);
    }
}
