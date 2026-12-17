using Microsoft.AspNetCore.Mvc;
using Nimbus.API.Models.Requests;
using Nimbus.Domain.Common;
using Nimbus.Domain.Constants;
using Nimbus.Domain.Dtos.Files;
using Nimbus.Domain.Exceptions;
using Nimbus.Infrastructure.Services.Interfaces;
using Nimbus.API.Authorization;
using Nimbus.Domain.Enums;

namespace Nimbus.API.Controllers;

public class FilesController : BaseController
{
    public FilesController(IServiceManager serviceManager) : base(serviceManager)
    {
    }

    [HttpGet("upload-config")]
    [ProducesResponseType<ApiResponse<UploadConfigDto>>(StatusCodes.Status200OK)]
    public IActionResult GetUploadConfig()
        => Ok(ApiResponse<UploadConfigDto>.Success(_serviceManager.FileObject.GetUploadConfig()));

    #region Direct upload (multipart/form-data)

    [HttpPost("upload")]
    [RequirePermission(PermissionFunction.Files, PermissionAction.Upload)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<ApiResponse<List<FileObjectDto>>>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Upload([FromForm] UploadFilesRequest request, CancellationToken ct)
    {
        var fileRef = new FileRef(request.RefName, request.RefKey);
        var results = new List<FileObjectDto>(request.Files.Count);
        foreach (var file in request.Files)
        {
            await using var stream = file.OpenReadStream();
            results.Add(await _serviceManager.FileObject.UploadAsync(stream, file.FileName, file.ContentType, file.Length, fileRef, ct));
        }

        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<List<FileObjectDto>>.Success(results, StatusCodes.Status201Created));
    }

    #endregion

    #region Chunked upload (S3 multipart upload)

    [HttpPost("multipart/initiate")]
    [RequirePermission(PermissionFunction.Files, PermissionAction.Upload)]
    [ProducesResponseType<ApiResponse<MultipartUploadSessionDto>>(StatusCodes.Status201Created)]
    public async Task<IActionResult> InitiateMultipart([FromBody] InitiateMultipartUploadRequest request, CancellationToken ct)
    {
        var result = await _serviceManager.FileObject.InitiateMultipartUploadAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<MultipartUploadSessionDto>.Success(result, StatusCodes.Status201Created));
    }

    [HttpPut("multipart/{fileId:guid}/parts/{partNumber:int}")]
    [RequirePermission(PermissionFunction.Files, PermissionAction.Upload)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<ApiResponse<UploadedPartDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UploadPart(Guid fileId, int partNumber, [FromForm] UploadPartRequest request, CancellationToken ct)
    {
        await using var stream = request.Chunk.OpenReadStream();
        var result = await _serviceManager.FileObject.UploadPartAsync(fileId, partNumber, stream, request.Chunk.Length, ct);
        return Ok(ApiResponse<UploadedPartDto>.Success(result));
    }

    [HttpPost("multipart/{fileId:guid}/presigned-urls")]
    [RequirePermission(PermissionFunction.Files, PermissionAction.Upload)]
    [ProducesResponseType<ApiResponse<List<PresignedPartUrlDto>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPartUploadUrls(Guid fileId, [FromBody] GetPartUploadUrlsRequest? request, CancellationToken ct)
    {
        var result = await _serviceManager.FileObject.GetPartUploadUrlsAsync(fileId, request?.PartNumbers, ct);
        return Ok(ApiResponse<List<PresignedPartUrlDto>>.Success(result));
    }

    [HttpGet("multipart/{fileId:guid}/parts")]
    [RequirePermission(PermissionFunction.Files, PermissionAction.Read)]
    [ProducesResponseType<ApiResponse<List<UploadedPartDto>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUploadedParts(Guid fileId, CancellationToken ct)
    {
        var result = await _serviceManager.FileObject.GetUploadedPartsAsync(fileId, ct);
        return Ok(ApiResponse<List<UploadedPartDto>>.Success(result));
    }

    [HttpPost("multipart/{fileId:guid}/complete")]
    [RequirePermission(PermissionFunction.Files, PermissionAction.Upload)]
    [ProducesResponseType<ApiResponse<FileObjectDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CompleteMultipart(Guid fileId, [FromBody] CompleteMultipartUploadRequest? request, CancellationToken ct)
    {
        var result = await _serviceManager.FileObject.CompleteMultipartUploadAsync(fileId, request ?? new(), ct);
        return Ok(ApiResponse<FileObjectDto>.Success(result));
    }

    [HttpDelete("multipart/{fileId:guid}")]
    [RequirePermission(PermissionFunction.Files, PermissionAction.Delete)]
    [ProducesResponseType<ApiResponse<bool>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AbortMultipart(Guid fileId, CancellationToken ct)
    {
        await _serviceManager.FileObject.AbortMultipartUploadAsync(fileId, ct);
        return Ok(ApiResponse<bool>.Success(true));
    }

    #endregion

    #region Query / download / delete

    [HttpGet]
    [RequirePermission(PermissionFunction.Files, PermissionAction.Read)]
    [ProducesResponseType<PagedApiResponse<FileObjectDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Search([FromQuery] FileSearchRequest request, CancellationToken ct)
    {
        var (items, total) = await _serviceManager.FileObject.SearchAsync(request, ct);
        var totalPage = (int)Math.Ceiling(total / (double)request.PageSize);
        return Ok(PagedApiResponse<FileObjectDto>.Success(items, total, totalPage));
    }

    [HttpGet("ref/{refName}/{refKey}")]
    [RequirePermission(PermissionFunction.Files, PermissionAction.Read)]
    [ProducesResponseType<ApiResponse<List<FileObjectDto>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByRef(string refName, string refKey, CancellationToken ct)
    {
        var result = await _serviceManager.FileObject.GetByRefAsync(refName, refKey, ct);
        return Ok(ApiResponse<List<FileObjectDto>>.Success(result));
    }

    [HttpPut("{id:guid}/ref")]
    [RequirePermission(PermissionFunction.Files, PermissionAction.Update)]
    [ProducesResponseType<ApiResponse<FileObjectDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateRef(Guid id, [FromBody] UpdateFileRefRequest request, CancellationToken ct)
    {
        var result = await _serviceManager.FileObject.UpdateRefAsync(id, request, ct);
        return Ok(ApiResponse<FileObjectDto>.Success(result));
    }

    [HttpGet("{id:guid}")]
    [RequirePermission(PermissionFunction.Files, PermissionAction.Read)]
    [ProducesResponseType<ApiResponse<FileObjectDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await _serviceManager.FileObject.GetByIdAsync(id, ct);
        return Ok(ApiResponse<FileObjectDto>.Success(result));
    }

    [HttpGet("{id:guid}/download")]
    [RequirePermission(PermissionFunction.Files, PermissionAction.Download)]
    [ProducesResponseType<FileStreamResult>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var file = await _serviceManager.FileObject.DownloadAsync(id, ct);
        Response.ContentLength = file.Length;
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpGet("{id:guid}/download-url")]
    [RequirePermission(PermissionFunction.Files, PermissionAction.Download)]
    [ProducesResponseType<ApiResponse<PresignedUrlDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDownloadUrl(Guid id, CancellationToken ct)
    {
        var result = await _serviceManager.FileObject.GetDownloadUrlAsync(id, ct);
        return Ok(ApiResponse<PresignedUrlDto>.Success(result));
    }

    [HttpDelete("{id:guid}")]
    [RequirePermission(PermissionFunction.Files, PermissionAction.Delete)]
    [ProducesResponseType<ApiResponse<bool>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _serviceManager.FileObject.DeleteAsync(id, ct);
        return Ok(ApiResponse<bool>.Success(true));
    }

    #endregion
}
