using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using SpireSelect.Selection;

namespace SpireSelect.Modes;

internal sealed partial class ResumeView : SubmenuView
{
    private readonly LoadRunLobby lobby;
    private readonly List<PartyMember> members;
    private readonly string title, english, hp, gold, act, floor, ascension;
    private readonly bool blitz, dread;
    private readonly Texture2D heart, stairs;
    private readonly Texture2D? coin;
    private readonly Control animation;
    private readonly SubViewport viewport;
    private readonly Portrait portrait = new();
    private readonly NConfirmButton ready;
    private readonly NBackButton cancel;
    private ButtonState readyState, cancelState;
    private int connected;
    protected override int Count => members.Count;
    private ResumeLayout Page => new(layout);
    protected override Rect2 BackBox => back.IsEnabled ? layout.Back : new(-600, -600, 162, 70);

    public static bool Supports(SerializableRun run, bool rotating) =>
        (!rotating || run.GameMode == GameMode.Dread) && run.Players.Count is >= 1 and <= PartyMember.Capacity && !run.DailyTime.HasValue &&
        (run.GameMode == GameMode.Standard || (run.GameMode is GameMode.Blitz or GameMode.Dread && !CustomLoadHint.HasCustomRules(run)));

    public static (string Act, string Floor, string Ascension) Progress(SerializableRun run, int level)
    {
        string format = run.GameMode is GameMode.Blitz or GameMode.Dread ? "0" : "00";
        return ((run.CurrentActIndex + 1).ToString(format), run.VisitedMapCoords.Count.ToString(format), level.ToString(format));
    }

    public static SubmenuView? Create(NMultiplayerLoadGameScreen screen, bool zh)
    {
        var lobby = AccessTools.Field(typeof(NMultiplayerLoadGameScreen), "_runLobby")?.GetValue(screen) as LoadRunLobby;
        if (lobby == null || !Supports(lobby.Run, screen.GetNode<Control>("%RotatingImage").Visible)) return null;
        return CustomLoadHint.Matches(lobby.Run)
            ? new CustomLoadView(screen, lobby, zh)
            : new ResumeView(screen, lobby, zh);
    }

    private ResumeView(NMultiplayerLoadGameScreen screen, LoadRunLobby lobby, bool zh) : base(screen, zh)
    {
        this.lobby = lobby;
        blitz = lobby.Run.GameMode == GameMode.Blitz;
        dread = lobby.Run.GameMode == GameMode.Dread;
        members = PartyMember.FromSave(lobby);

        var info = screen.GetNode<Control>("InfoPanel/VBoxContainer");
        var values = info.GetNode<Control>("HpGoldSpacer/HpGold");
        hp = values.GetNode<Label>("Hp/Label").Text;
        gold = blitz ? "" : values.GetNode<Label>("Gold/Label").Text;
        heart = values.GetNode<TextureRect>("Hp/Icon").Texture;
        coin = blitz ? null : values.GetNode<TextureRect>("Gold/Icon").Texture;
        stairs = info.GetNode<TextureRect>("RunLocation/Icon").Texture;
        (act, floor, ascension) = Progress(lobby.Run, screen.GetNode<NAscensionPanel>("%AscensionPanel").Ascension);
        title = info.GetNode<Label>("Name").Text;
        var key = members[0].Character.Title.LocEntryKey;
        var fallback = AccessTools.Field(typeof(LocTable), "_fallback")?
            .GetValue(LocManager.Instance.GetTable("characters")) as LocTable;
        english = zh && fallback?.HasEntry(key) == true ? fallback.GetRawText(key).ToUpperInvariant() : "";
        ready = screen.GetNode<NConfirmButton>("ConfirmButton");
        cancel = screen.GetNode<NBackButton>("UnreadyButton");
        viewport = screen.GetNode<SubViewport>("SubViewportContainer/SubViewport");
        animation = viewport.GetNode<Control>("AnimatedBg");
        if (animation.GetChildCount() != 1 || string.IsNullOrWhiteSpace(title) || heart == null || (!blitz && coin == null) || stairs == null)
            throw new InvalidOperationException("Incomplete multiplayer load scene");
    }

    protected override void Mount()
    {
        // Draw the existing live viewport on paper. Do not duplicate or reparent the game's Spine scene.
        if (dread) DreadPortrait.Mount(viewport, restore);
        else
        {
            var transparent = viewport.TransparentBg;
            restore.Remember(viewport, () => viewport.TransparentBg = transparent);
            viewport.TransparentBg = true;
        }
        restore.Remember(canvas, portrait.Dispose);
        void HidePanel(string path)
        {
            var node = screen.GetNode<Control>(path);
            var behavior = node.MouseBehaviorRecursive;
            restore.Remember(node, () => node.MouseBehaviorRecursive = behavior);
            node.MouseBehaviorRecursive = Control.MouseBehaviorRecursiveEnum.Disabled;
            restore.Fade(node);
        }
        foreach (string path in new[] { "SubViewportContainer", "InfoPanel", "AscensionPanel", "RemotePlayerLoadContainer", "NinePatchRect" })
            HidePanel(path);
        if (blitz) HidePanel("%BlitzPlaceholder");
        foreach (var button in new NButton[] { ready, cancel })
        {
            restore.Fade(button);
            restore.Geometry(button);
            button.PivotOffset = Vector2.Zero;
        }
        if (blitz) GD.Print($"[Endfield-UI] Blitz resume via MultiplayerLoadScreen: {lobby.NetService.Type}, {Count} players");
    }

    protected override void Refresh(Vector2 mouse, bool resized, ref HashCode hash)
    {
        connected = PartyMember.RefreshSaved(members, lobby.Players);
        foreach (var member in members)
        {
            hash.Add(member.Connected);
            hash.Add(member.Ready);
        }
        hash.Add(viewport.Size);
        float seconds = (float)screen.GetProcessDeltaTime();
        ButtonState Step(NButton button, Rect2 box, ButtonState state) => state.Step(button.IsEnabled,
            ModeLayout.Highlighted(box, mouse, directional, button.HasFocus(), button.IsEnabled),
            ButtonPatch.Pressed(button), seconds, ButtonPatch.Motion);
        readyState = Step(ready, Page.Ready, readyState);
        cancelState = Step(cancel, Page.Cancel, cancelState);
        hash.Add(ready.IsEnabled);
        hash.Add(cancel.IsEnabled);
        hash.Add(readyState);
        hash.Add(cancelState);
    }

    protected override void AlignContent()
    {
        var page = Page;
        Vector2 size = viewport.Size;
        if (size.X > 0 && size.Y > 0)
        {
            float scale = page.ArtScale(size);
            var character = members[0].Character.Id.Entry;
            var origin = blitz || dread ? page.BlitzOrigin : page.HeroOrigin;
            var target = page.Source(size).Position + (origin - page.Art.Position) * scale;
            portrait.Update(animation, character, target, scale * (blitz || dread ? ResumeLayout.BlitzScale(character) : 1));
        }
        // Disabled back and unready controls slide through the same corner.
        Place(ready, ready.IsEnabled ? page.Ready : new(-600, -600, 296, 72), Vector2.Zero);
        Place(cancel, cancel.IsEnabled ? page.Cancel : new(-600, -600, 206, 70), Vector2.Zero);
    }
}
