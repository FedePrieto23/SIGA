using Microsoft.AspNetCore.Identity;

namespace Siga.Web.Data;

public class ApplicationUser : IdentityUser
{
    public bool AdministradorPlataforma
    {
        get; set;
    }
}
