namespace DataBuildra.Api;

public static class ProjectRootPolicy
{
    public static string Validate(string value)
    {
        if (!Path.IsPathRooted(value)) throw new ArgumentException("projectRoot deve ser um caminho absoluto.");
        var root = Path.GetFullPath(value);
        var allowed = Environment.GetEnvironmentVariable("DATABUILDRA_PROJECTS_ROOT");
        if (string.IsNullOrWhiteSpace(allowed)) throw new ArgumentException("DATABUILDRA_PROJECTS_ROOT deve definir o workspace autorizado.");
        var allowedRoot = Path.GetFullPath(allowed).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!root.StartsWith(allowedRoot, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) throw new ArgumentException("projectRoot está fora do workspace autorizado.");
        var directory = new DirectoryInfo(root);
        if (!directory.Exists) throw new ArgumentException("projectRoot deve ser um diretório existente e não vinculado.");
        for (var current = directory; current is not null && current.FullName.StartsWith(allowedRoot, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal); current = current.Parent)
            if (current.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new ArgumentException("projectRoot não pode atravessar symlink/junction.");
        return root;
    }
}
