namespace Nimbus.Domain.Entities;

public class RolePermission : BaseEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid RoleId { get; set; }
    public ApplicationRole Role { get; set; } = null!;
    /// <summary>Enum name or * for the full-access pair.</summary>
    public string Function { get; set; } = string.Empty;
    /// <summary>Enum name or * for the full-access pair.</summary>
    public string Action { get; set; } = string.Empty;
}
