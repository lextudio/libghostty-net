using System.Reflection;

namespace LibGhostty.Net.Tests;

internal static class TestAssetLocator
{
    public static string RequireGhosttyLibrary() => GhosttyRuntimeAssets.ResolveGhosttyLibrary();
}

/// <summary>Runs every [Fact] here: a test runner for .NET does not start in the runtime of a browser.</summary>
internal static class Program
{
    private static int Main()
    {
        var passed = 0;
        var failed = 0;
        foreach (var type in typeof(Program).Assembly.GetTypes().OrderBy(type => type.Name, StringComparer.Ordinal))
        {
            foreach (var test in type.GetMethods().Where(method => method.GetCustomAttribute<FactAttribute>() is not null))
            {
                try
                {
                    var instance = Activator.CreateInstance(type);
                    try
                    {
                        test.Invoke(instance, null);
                    }
                    finally
                    {
                        (instance as IDisposable)?.Dispose();
                    }

                    passed++;
                }
                catch (Exception exception)
                {
                    failed++;
                    Console.WriteLine($"FAILED {type.Name}.{test.Name}: {(exception as TargetInvocationException)?.InnerException ?? exception}");
                }
            }
        }

        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 && passed > 0 ? 0 : 1;
    }
}
