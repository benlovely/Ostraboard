namespace SQLBI.Whiteboard.Core.Updates;

/// <summary>
/// Whether the app offers its own update checks and a Preferences → Updates category.
/// Set <see cref="PreferencesAndChecks"/> to <see langword="true"/> and rebuild to restore
/// that UI for winget, MSI, and portable builds. Microsoft Store installs never show
/// Updates regardless of this flag.
/// </summary>
public static class InAppUpdateOffer
{
    public const bool PreferencesAndChecks = false;
}