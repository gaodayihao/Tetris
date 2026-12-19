using Xunit;

namespace Tetris.Core.Tests;

public sealed class AssemblyDependencyTests
{
    private static readonly string[] ForbiddenPrefixes =
    [
        "GodotSharp",
        "System.Net",
        "System.Security.Cryptography",
    ];

    [Fact]
    public void CoreAssemblyMustNotReferenceForbiddenAssemblies()
    {
        var referenced = typeof(CoreInfo).Assembly.GetReferencedAssemblies();
        var violations = new List<string>();

        foreach (var asm in referenced)
        {
            var name = asm.Name ?? string.Empty;
            foreach (var prefix in ForbiddenPrefixes)
            {
                if (string.Equals(name, prefix, StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith(prefix + ".", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add(name);
                }
            }
        }

        Assert.Empty(violations);
    }
}
