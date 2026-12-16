using FluentValidation;
using Nimbus.Domain.Dtos.Auth;

namespace Nimbus.API.Validators.Auth;

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Username).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(256);
    }
}

public class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.Username)
            .NotEmpty()
            .MaximumLength(100).WithMessage("Username phải từ 1 đến 100 ký tự.");

        RuleFor(x => x.Password)
            .NotEmpty()
            .Length(12, 256).WithMessage("Password phải từ 12 đến 256 ký tự.");

        RuleFor(x => x.RoleIds).NotNull();
        RuleForEach(x => x.RoleIds).NotEmpty();
    }
}

public class ReplaceUserRolesRequestValidator : AbstractValidator<ReplaceUserRolesRequest>
{
    public ReplaceUserRolesRequestValidator()
    {
        RuleFor(x => x.RoleIds).NotNull();
        RuleForEach(x => x.RoleIds).NotEmpty();
    }
}

public class PermissionGrantDtoValidator : AbstractValidator<PermissionGrantDto>
{
    public PermissionGrantDtoValidator()
    {
        RuleFor(x => x.Function).IsInEnum().WithMessage("Quyền không hợp lệ.");
        RuleFor(x => x.Action).IsInEnum().WithMessage("Quyền không hợp lệ.");
    }
}

public class CreateRoleRequestValidator : AbstractValidator<CreateRoleRequest>
{
    public CreateRoleRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100).WithMessage("Tên role phải từ 1 đến 100 ký tự.");

        RuleFor(x => x.Permissions).NotNull();
        RuleForEach(x => x.Permissions)
            .NotNull()
            .SetValidator(new PermissionGrantDtoValidator());
    }
}

public class ReplaceRolePermissionsRequestValidator : AbstractValidator<ReplaceRolePermissionsRequest>
{
    public ReplaceRolePermissionsRequestValidator()
    {
        RuleFor(x => x.Permissions).NotNull();
        RuleForEach(x => x.Permissions)
            .NotNull()
            .SetValidator(new PermissionGrantDtoValidator());
    }
}
