using System.Security.Principal;

namespace OpenSpark.Desktop;

// Files in the user's profile can be changed without admin rights, so never trust them while elevated.
internal static class Elevation
{
    public static bool IsAdmin { get; } =
        new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
}
