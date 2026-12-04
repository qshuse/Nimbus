namespace Nimbus.Domain.Common;

public class PagedApiResponse<T> : ApiResponse<List<T>>
{
    public long TotalCount { get; set; }
    public int TotalPage { get; set; }

    public PagedApiResponse() { }

    private PagedApiResponse(List<T> data, long totalCount, int totalPage, int statusCode)
        : base(statusCode, data)
    {
        TotalCount = totalCount;
        TotalPage = totalPage;
    }

    public static PagedApiResponse<T> Success(List<T> data, long totalCount, int totalPage, int statusCode = 200)
        => new(data, totalCount, totalPage, statusCode);
}
