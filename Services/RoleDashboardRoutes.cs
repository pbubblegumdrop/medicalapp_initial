namespace medicalapp.Services;

public static class RoleDashboardRoutes
{
    public static (string Controller, string Action) FromRoles(IEnumerable<string> roles)
    {
        var roleSet = roles.ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (roleSet.Contains("Admin"))
        {
            return ("Admin", "Dashboard");
        }

        if (roleSet.Contains("Doctor"))
        {
            return ("Doctor", "Dashboard");
        }

        if (roleSet.Contains("Receptionist"))
        {
            return ("Receptionist", "Dashboard");
        }

        return ("Patient", "Dashboard");
    }

    public static (string Controller, string Action)? FromPrincipal(System.Security.Claims.ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        if (user.IsInRole("Admin"))
        {
            return ("Admin", "Dashboard");
        }

        if (user.IsInRole("Doctor"))
        {
            return ("Doctor", "Dashboard");
        }

        if (user.IsInRole("Receptionist"))
        {
            return ("Receptionist", "Dashboard");
        }

        if (user.IsInRole("Patient"))
        {
            return ("Patient", "Dashboard");
        }

        return null;
    }
}
