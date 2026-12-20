using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Screens.Bestiary;
using MegaCrit.Sts2.Core.Nodes.Screens.CardLibrary;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.CustomRun;
using MegaCrit.Sts2.Core.Nodes.Screens.DailyRun;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.ProfileScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.PauseMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.PotionLab;
using MegaCrit.Sts2.Core.Nodes.Screens.RelicCollection;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.StatsScreen;

namespace SpireSelect.Modes;

[HarmonyPatch(typeof(NSubmenuStack), nameof(NSubmenuStack.Push))]
internal static class ModePatch
{
    // Only after the game has refreshed unlocks. A pop closes the session, a push merely hides it.
    [HarmonyPostfix]
    private static void Open(NSubmenu __0)
    {
        if (__0 is not (NSingleplayerSubmenu or NMultiplayerSubmenu or NMultiplayerHostSubmenu or NMultiplayerLoadGameScreen or NCustomRunScreen or NCustomRunLoadScreen
            or NPauseMenu or NDailyRunScreen or NDailyRunLoadScreen or NProfileScreen or NJoinFriendScreen or NCompendiumSubmenu or NCardLibrary or NRelicCollection or NPotionLab or NBestiary or NStatsScreen or NRunHistory)) return;
        if (!UiScope.IsGameType(__0.GetType())) return;
        var language = LocManager.Instance?.Language;
        if (language is not ("zhs" or "eng")) return;
        SubmenuView? view = null;
        try
        {
            bool zh = language == "zhs";
            if (__0 is NCustomRunScreen custom)
            {
                if (!CustomView.Supports(custom.Lobby.NetService.Type)) return;
                view = new CustomView(custom, zh);
                view.Attach();
                return;
            }
            if (__0 is NMultiplayerLoadGameScreen resume)
            {
                view = ResumeView.Create(resume, zh);
                view?.Attach();
                return;
            }
            view = __0 switch
            {
                NCustomRunLoadScreen saved => new CustomLoadView(saved, zh),
                NDailyRunLoadScreen load => new DailyView(load, zh),
                NDailyRunScreen daily => new DailyView(daily, zh),
                NProfileScreen profiles => new ProfileView(profiles, zh),
                NPauseMenu pause => new PauseView(pause, zh),
                NJoinFriendScreen friends => new FriendView(friends, zh),
                NCompendiumSubmenu library => new CompendiumView(library, zh),
                NCardLibrary cards => new CardLibraryView(cards, zh),
                NRunHistory runs => new HistoryView(runs, zh),
                NStatsScreen stats => new StatsView(stats, zh),
                NBestiary book => new BestiaryView(book, zh),
                NPotionLab lab => new PotionLabView(lab, zh),
                NRelicCollection relics => new RelicCollectionView(relics, zh),
                _ => new ModeView(__0, zh)
            };
            view.Attach();
        }
        catch (Exception error)
        {
            view?.Dispose();
            GD.PushWarning($"[Endfield-UI] Original {__0.GetType().Name} retained: {error.GetType().Name}");
        }
    }
}
