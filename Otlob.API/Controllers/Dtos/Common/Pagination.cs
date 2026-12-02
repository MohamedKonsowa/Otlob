namespace Otlob.API.Controllers.Dtos.Common
{
    public class Pagination<T>(int pageIndex, int pageSize, int count, IReadOnlyList<T> data)
    {
        public int PageIndex { get; } = pageIndex;
        public int PageSize { get; } = pageSize;

        // Total number of items that match the filter, across all pages.
        public int Count { get; } = count;

        public IReadOnlyList<T> Data { get; } = data;
    }
}
