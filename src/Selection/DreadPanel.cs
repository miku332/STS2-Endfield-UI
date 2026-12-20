using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.Dread;
using MegaCrit.Sts2.Core.Nodes.Vfx.Ui;

namespace SpireSelect.Selection;

internal sealed class DreadPanel
{
    private readonly NDreadScreen screen;
    private readonly bool party;
    private readonly RichTextLabel labels, values;
    private readonly System.Reflection.FieldInfo rotating, transition;
    private readonly TextureRect largeIcon;
    public readonly NCharacterSelectButton RotationButton;
    public readonly NChainVisualization Chain;
    public readonly NDreadBeginRotationTickbox Tick;
    public readonly TextureRect RotationIcon;
    public readonly SubViewport Viewport;
    public readonly string Description, TickCaption;
    public bool Continuing { get; private set; }
    public bool Rotating => Continuing || (Tick.Visible && Tick.IsTicked);
    public CharacterModel Character { get; private set; } = null!;
    public int Streak { get; private set; }
    public string RecordLabels => labels.Text;
    public string RecordValues => values.Text;

    public DreadPanel(NDreadScreen screen, bool party)
    {
        this.screen = screen;
        this.party = party;
        System.Reflection.FieldInfo Field(string name) => AccessTools.Field(typeof(NDreadScreen), name)
            ?? throw new MissingFieldException(name);
        rotating = Field("_rotatingCharacter");
        transition = Field("_rotatingDisplayCharacterOverride");
        // This button also exists before the first rotation, with no Character assigned.
        RotationButton = Field("_rotatingCharacterButton").GetValue(screen) as NCharacterSelectButton
            ?? throw new InvalidOperationException("Missing rotation button");
        Chain = screen.GetNode<NChainVisualization>("%DreadWinStreak");
        Tick = screen.GetNode<NDreadBeginRotationTickbox>("%RotatingTickbox");
        RotationIcon = screen.GetNode<TextureRect>("%TickboxRotatingImage");
        largeIcon = screen.GetNode<TextureRect>("%RotatingImage");
        Viewport = screen.GetNode<SubViewport>("SubViewportContainer/SubViewport");
        labels = screen.GetNode<RichTextLabel>("%ScoreLabels");
        values = screen.GetNode<RichTextLabel>("%ScoreValues");
        Description = new LocString("main_menu_ui", party ? "DREAD_MP.description" : "DREAD.description")
            .GetFormattedText().Replace("\n\n", "\n");
        TickCaption = new LocString("main_menu_ui", "DREAD_ROTATION_TICKBOX").GetFormattedText();
    }

    public void Mount(Restore restore)
    {
        DreadPortrait.Mount(Viewport, restore);
        foreach (var path in new[] { "%DreadNameText", "ScoreContainer" })
        {
            var hidden = screen.GetNode<Control>(path);
            var input = hidden.MouseBehaviorRecursive;
            restore.Remember(hidden, () => hidden.MouseBehaviorRecursive = input);
            hidden.MouseBehaviorRecursive = Control.MouseBehaviorRecursiveEnum.Disabled;
            restore.Fade(hidden);
        }
        restore.Fade(largeIcon);
        restore.Fade(Tick.GetNode<Control>("Container"));
        restore.Geometry(Tick);
        restore.Geometry(Chain);
        var tint = Chain.Modulate;
        restore.Remember(Chain, () => Chain.Modulate = tint);
        Chain.Modulate = UiTheme.Ink;
        var arrow = RotationButton.GetNode<TextureRect>("%Rotating");
        restore.Geometry(arrow);
        arrow.Scale = Vector2.One * .45f;
        arrow.Position = new(RotationButton.Size.X - arrow.PivotOffset.X - 19, 21 - arrow.PivotOffset.Y);
    }

    public void Read(NCharacterSelectButton selected)
    {
        Continuing = selected == RotationButton;
        Character = Continuing ? (transition.GetValue(screen) ?? rotating.GetValue(screen)) as CharacterModel
            ?? throw new InvalidOperationException("Missing rotation character") : selected.Character;
        Streak = AscensionHelper.GetDreadStreak(Character, party, Rotating);
    }

    public string NextCaption()
    {
        var caption = new LocString("main_menu_ui", "DREAD_ROTATION_CHARACTER");
        caption.Add("CharacterName", Character.ShortTitle);
        return caption.GetFormattedText();
    }
}
