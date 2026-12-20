namespace SpireSelect;

internal static class DialogRules
{
    public static DialogIcon Icon(DialogKind kind, bool yes) => kind switch
    {
        DialogKind.FirstRun => DialogIcon.None,
        DialogKind.MapSaved => yes ? DialogIcon.Folder : DialogIcon.Check,
        DialogKind.DeleteProfile when yes => DialogIcon.Trash,
        _ => yes ? DialogIcon.Check : DialogIcon.Cross
    };

    // Match all four keys, including their tables. Other mods use the same scene
    // for unrelated prompts and can give the two buttons very different meanings.
    public static DialogKind Identify(string header, string body, string? no, string yes) =>
        (header, body, no, yes) switch
        {
            ("main_menu_ui/QUIT_CONFIRM_POPUP.header", "main_menu_ui/QUIT_CONFIRM_POPUP.body",
                "main_menu_ui/GENERIC_POPUP.cancel", "main_menu_ui/GENERIC_POPUP.confirm") => DialogKind.Quit,
            ("main_menu_ui/ABANDON_RUN_CONFIRMATION.header", "main_menu_ui/ABANDON_RUN_CONFIRMATION.body",
                "main_menu_ui/GENERIC_POPUP.cancel", "main_menu_ui/GENERIC_POPUP.confirm") => DialogKind.Abandon,
            ("main_menu_ui/PROFILE_SCREEN.DELETE_CONFIRM_POPUP.title", "main_menu_ui/PROFILE_SCREEN.DELETE_CONFIRM_POPUP.description",
                "main_menu_ui/PROFILE_SCREEN.DELETE_CONFIRM_POPUP.cancel", "main_menu_ui/PROFILE_SCREEN.DELETE_CONFIRM_POPUP.delete") => DialogKind.DeleteProfile,
            ("map/SHARE_POPUP.title", "map/SHARE_POPUP.description",
                "main_menu_ui/GENERIC_POPUP.ok", "map/SHARE_POPUP.open") => DialogKind.MapSaved,
            ("settings_ui/RESET_CONFIRMATION.header",
                "settings_ui/RESET_GRAPHICS_CONFIRMATION.body" or "settings_ui/RESET_GAMEPLAY_CONFIRMATION.body",
                "main_menu_ui/GENERIC_POPUP.cancel", "main_menu_ui/GENERIC_POPUP.confirm") => DialogKind.Reset,
            ("gameplay_ui/CONFIRM_LOAD_SAVE.header", "gameplay_ui/CONFIRM_LOAD_SAVE.body",
                "gameplay_ui/CONFIRM_LOAD_SAVE.cancel", "gameplay_ui/CONFIRM_LOAD_SAVE.confirm") => DialogKind.Load,
            ("main_menu_ui/STEAM_STOPPED_ERROR.title", "main_menu_ui/STEAM_STOPPED_ERROR.description",
                null, "main_menu_ui/GENERIC_POPUP.ok") => DialogKind.Error,
            ("main_menu_ui/NETWORK_ERROR.header", "main_menu_ui/NETWORK_ERROR.TIMEOUT.body" or
                "main_menu_ui/NETWORK_ERROR.HOST.TIMEOUT.body", null, "main_menu_ui/GENERIC_POPUP.ok") => DialogKind.Timeout,
            _ => DialogKind.Unknown
        };
}
