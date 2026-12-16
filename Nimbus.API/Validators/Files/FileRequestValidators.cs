using FluentValidation;
using Nimbus.API.Models.Requests;
using Nimbus.Domain.Dtos.Files;

namespace Nimbus.API.Validators.Files;

public class UploadFilesRequestValidator : AbstractValidator<UploadFilesRequest>
{
    public UploadFilesRequestValidator()
    {
        RuleFor(x => x.Files)
            .NotEmpty().WithMessage("At least one file is required.");

        RuleForEach(x => x.Files)
            .NotNull().WithMessage("File is required.");

        RuleFor(x => x.RefName).MaximumLength(100);
        RuleFor(x => x.RefKey).MaximumLength(100);
    }
}

public class UploadPartRequestValidator : AbstractValidator<UploadPartRequest>
{
    public UploadPartRequestValidator()
    {
        RuleFor(x => x.Chunk)
            .NotNull().WithMessage("Chunk is required.");
    }
}

public class GetPartUploadUrlsRequestValidator : AbstractValidator<GetPartUploadUrlsRequest>
{
    public GetPartUploadUrlsRequestValidator()
    {
        RuleForEach(x => x.PartNumbers)
            .InclusiveBetween(1, 10_000);
    }
}

public class InitiateMultipartUploadRequestValidator : AbstractValidator<InitiateMultipartUploadRequest>
{
    public InitiateMultipartUploadRequestValidator()
    {
        RuleFor(x => x.FileName)
            .NotEmpty()
            .MaximumLength(255);

        RuleFor(x => x.ContentType).MaximumLength(255);

        RuleFor(x => x.Size)
            .GreaterThan(0).WithMessage("Size must be greater than 0.");

        RuleFor(x => x.RefName).MaximumLength(100);
        RuleFor(x => x.RefKey).MaximumLength(100);
    }
}

public class UpdateFileRefRequestValidator : AbstractValidator<UpdateFileRefRequest>
{
    public UpdateFileRefRequestValidator()
    {
        RuleFor(x => x.RefName).MaximumLength(100);
        RuleFor(x => x.RefKey).MaximumLength(100);
    }
}

public class FileSearchRequestValidator : AbstractValidator<FileSearchRequest>
{
    public FileSearchRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}

public class PartETagRequestValidator : AbstractValidator<PartETagRequest>
{
    public PartETagRequestValidator()
    {
        RuleFor(x => x.PartNumber).InclusiveBetween(1, 10_000);
        RuleFor(x => x.ETag).NotEmpty();
    }
}

public class CompleteMultipartUploadRequestValidator : AbstractValidator<CompleteMultipartUploadRequest>
{
    public CompleteMultipartUploadRequestValidator()
    {
        RuleForEach(x => x.Parts)
            .NotNull()
            .SetValidator(new PartETagRequestValidator());
    }
}
