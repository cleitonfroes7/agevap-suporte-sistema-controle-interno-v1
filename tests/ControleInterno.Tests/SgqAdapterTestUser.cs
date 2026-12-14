// Compile the provided SGQ adapter against its Identity contract without editing the SGQ reference project.
using Microsoft.AspNetCore.Identity;

namespace GestaoDeQualidade.Areas.Identity.Data;

public sealed class AGEVAPUser : IdentityUser
{
    public string? Nome { get; set; }
    public bool Ativado { get; set; }
}
