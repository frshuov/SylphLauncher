namespace SylphLauncher.Core;

public enum LauncherError
{
    InvalidClientId,
    ClientNotConfigured,
    AccountNotFound,
    MissingMinecraftToken,
    SignInRequired,
    SessionExpired,
    OnlineAccountRequired,
    OfflineLicenseUnavailable,
    InvalidEntitlements,
    InvalidProfile,
    ProfileNotFound,

    InvalidVersion,
    VersionInUse,
    LoaderVersionMismatch,
    InvalidMemory,
    InvalidResolution,
    InvalidPort,
    InvalidServer,
    SelectedJavaNotFound,
    JavaNotFound,
    GameJarNotFound,
    JavaStartFailed,
    OfflineLaunchRestricted,
    DemoLaunchRestricted,
    DemoRequiresLatestRelease,

    QuickPlayLogTooLarge,
    InvalidQuickPlayTarget,
    QuickPlayUnsupported,
    InvalidRealmRequest,
    CannotLeaveRealm,

    UnofficialVersion,
    ServerUnavailable,
    DownloadChecksumMismatch,
    ContentDownloadFailed,
    ContentChecksumMismatch
}

public sealed class LauncherException(LauncherError code, Exception? innerException = null)
    : Exception(code.ToString(), innerException)
{
    public LauncherError Code { get; } = code;
}
