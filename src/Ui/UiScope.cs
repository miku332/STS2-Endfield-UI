using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;

namespace SpireSelect;

internal static class UiScope
{
    // Patches on a base method can also run for mod-defined subclasses. Check the UI root,
    // not its data or child list, so added characters, settings tabs and menu items still work.
    public static bool IsGameType(Type type) => type.Assembly == typeof(NSubmenu).Assembly;
}
