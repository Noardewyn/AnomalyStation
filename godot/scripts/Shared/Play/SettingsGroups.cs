using Anomaly.Core.DmShim;

namespace Anomaly.Client.Shared;

/// <summary>
/// The header text of a foldable group of rows in the Settings window (Hud/OptionsPanel.cs, Group): ▾ and the title when the group is open,
/// ▸ and the title when it is folded, and then how many settings are inside.
/// </summary>
public static class SettingsGroups
{
    public static string Title(string title, bool open) => open ? I18n.T("▾ []", title) : I18n.T("▸ []", title);

    public static string Count(int settings) => settings == 1 ? I18n.T("· 1 setting") : I18n.T("· [] settings", settings);
}
