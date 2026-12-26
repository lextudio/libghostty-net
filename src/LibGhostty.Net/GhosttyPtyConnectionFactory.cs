namespace LibGhostty;

/// <summary>Starts a native PTY using the host operating system implementation.</summary>
public static class GhosttyPtyConnectionFactory
{
    /// <summary>Starts a process attached to a platform-native PTY.</summary>
    public static Task<IGhosttyPtyConnection> StartAsync(
        GhosttyPtyOptions options,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();
        if (OperatingSystem.IsBrowser())
        {
            throw new PlatformNotSupportedException("A browser cannot start processes.");
        }

        if (OperatingSystem.IsIOS())
        {
            throw new PlatformNotSupportedException("An iOS application cannot start processes.");
        }

        return OperatingSystem.IsWindows()
            ? WindowsPtyConnection.StartAsync(options, cancellationToken)
            : UnixPtyConnection.StartAsync(options, cancellationToken);
    }
}
