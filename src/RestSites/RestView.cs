using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;

namespace SpireSelect.RestSites;

internal sealed class RestView(NRestSiteRoom room, Player me, bool zh, Restore undo)
{
    private readonly Restore page = new();
    private readonly List<RestChoice> choices = new();
    private readonly List<NMultiplayerPlayerState> team = new();
    private HBoxContainer row = null!;
    private RichTextLabel description = null!;
    private RestChoice? mend;
    private Control preview = null!;
    private Texture2D? heart;
    private NRestSiteCharacter? target;
    private Control? reticle;
    private bool reticleVisible, dirty, stopped;
    private Vector2 viewport, rowSize;
    private RestTarget? forecast;

    public void Attach()
    {
        var screen = room.GetNode<Control>("ChoicesScreen");
        row = screen.GetNode<HBoxContainer>("ChoicesContainer");
        var header = screen.GetNode<Label>("Header");
        description = screen.GetNode<RichTextLabel>("Description");
        var title = zh ? new LocString("map", "LEGEND_REST.hoverTip.title").GetFormattedText() : "REST SITE";
        var tint = header.SelfModulate;
        undo.Remember(header, () => header.SelfModulate = tint);
        header.SelfModulate = Colors.Transparent;
        var heading = Layer(header, "SpireRestTitle");
        Paint(undo, heading, () => heading.RoomHeader(header.Size / 2, title, "REST SITE", zh));
        var color = description.SelfModulate;
        undo.Remember(description, () => description.SelfModulate = color);
        undo.Geometry(row);
        int gap = row.GetThemeConstant("separation");
        undo.Remember(row, () => row.AddThemeConstantOverride("separation", gap));
        undo.Remember(room, page.Dispose);
        description.SelfModulate = Colors.Transparent;
        if (room.Characters.Count > 1) AttachTeam(screen);
        Refresh();
        row.ChildOrderChanged += Invalidate;
        undo.Remember(row, () => row.ChildOrderChanged -= Invalidate);
        var tree = room.GetTree();
        tree.ProcessFrame += Step;
        undo.Remember(tree, () => tree.ProcessFrame -= Step);
        room.TreeExiting += Exit;
        undo.Remember(room, () => room.TreeExiting -= Exit);
        undo.Remember(room, () => stopped = true);
    }

    private Control Layer(Control parent, string name)
    {
        var layer = new Control { Name = name, MouseFilter = Control.MouseFilterEnum.Ignore };
        undo.Remember(layer, () => { layer.Hide(); layer.QueueFree(); });
        parent.AddChild(layer);
        if (layer.GetParent() != parent) throw new InvalidOperationException($"Cannot add {name}");
        return layer;
    }

    private void Paint(Restore scope, Control node, Action draw)
    {
        void Render()
        {
            if (stopped) return;
            try { draw(); }
            catch (Exception error) { RestPatch.RestoreRoom(undo, error); }
        }
        node.Draw += Render;
        scope.Remember(node, () => { node.Draw -= Render; node.QueueRedraw(); });
        node.QueueRedraw();
    }

    private void Exit() => undo.Dispose();
    private void Invalidate() => dirty = true;

    // Rebuild only after the game has finished removing and replacing its children.
    private void Refresh()
    {
        dirty = false;
        page.Dispose();
        choices.Clear();
        mend = null;
        foreach (var child in row.GetChildren())
        {
            if (child.IsQueuedForDeletion()) continue;
            if (child is not NRestSiteButton button || button.Option.GetType().Assembly != typeof(RestSiteOption).Assembly)
                throw new InvalidOperationException("Custom rest site option");
            var choice = new RestChoice(button, me, zh);
            choice.Attach(page);
            choices.Add(choice);
            if (button.Option is MendRestSiteOption) mend = choice;
            Paint(page, button, choice.Draw);
        }
        Arrange();
    }

    private void Arrange()
    {
        viewport = room.Size;
        if (forecast != null) preview.QueueRedraw();
        if (choices.Count == 0 || viewport.X <= 0 || viewport.Y <= 0) return;
        var layout = RestLayout.Fit(viewport, choices.Count, room.Characters.Count > 1);
        row.AddThemeConstantOverride("separation", layout.Gap);
        foreach (var choice in choices) choice.Resize(layout);
        rowSize = new(layout.RowWidth, layout.Height);
        AlignRow(layout.Top);
    }

    private void AlignRow(float top)
    {
        // HBoxContainer can retain its previous minimum size for one layout pass.
        row.Size = rowSize;
        row.Position = new(MathF.Round((viewport.X - row.Size.X) / 2), top);
    }

    private void Step()
    {
        if (stopped || !room.IsInsideTree()) return;
        try
        {
            if (dirty) Refresh();
            else if (viewport != room.Size) Arrange();
            else if (choices.Count > 0 && rowSize.X > 0 && row.Size != rowSize &&
                     row.GetCombinedMinimumSize().X <= rowSize.X && row.GetCombinedMinimumSize().Y <= rowSize.Y)
                AlignRow(RestLayout.Fit(viewport, choices.Count, room.Characters.Count > 1).Top);
            if (target != null)
            {
                if (mend?.Executing == true) UpdateTarget();
                else ClearTarget();
            }
            bool fullText = false;
            foreach (var choice in choices) fullText |= choice.Update(forecast);
            // Keep native rich text for relic-specific extra effects and long descriptions.
            var color = fullText ? Colors.White : Colors.Transparent;
            if (description.SelfModulate != color) description.SelfModulate = color;
        }
        catch (Exception error) { RestPatch.RestoreRoom(undo, error); }
    }

    private void AttachTeam(Control screen)
    {
        var ui = NRun.Instance!.GlobalUi;
        heart = ui.TopBar.Hp.GetNodeOrNull<TextureRect>("HpIcon")?.Texture;
        foreach (var state in ui.MultiplayerPlayerContainer.GetChildren().OfType<NMultiplayerPlayerState>())
        {
            if (state.HasMeta(Combat.PartySidebarPatch.Marker))
            {
                team.Add(state);
                Paint(undo, state, () =>
                {
                    if (forecast?.Player == state.Player) state.DrawRect(new(0, 0, 5, Combat.PartySidebarPatch.Bounds.Y), UiTheme.Yellow);
                });
                continue;
            }
            var player = state.Player;
            var label = state.GetNodeOrNull<Label>("TopInfoContainer/NameplateLabel");
            var health = state.GetNodeOrNull<Control>("HealthBar");
            if (label == null || health == null) continue;
            // Leave the portrait, connection flags, location icon and targeting hitbox in place.
            team.Add(state);
            undo.Fade(label);
            undo.Fade(health);
            Paint(undo, state, () => RestPaint.PlayerRow(state, label.Text, player, heart, forecast?.Player == player));
            void Changed(int before, int after) => state.QueueRedraw();
            player.Creature.CurrentHpChanged += Changed;
            player.Creature.MaxHpChanged += Changed;
            undo.Remember(room, () =>
            {
                player.Creature.CurrentHpChanged -= Changed;
                player.Creature.MaxHpChanged -= Changed;
            });
        }
        preview = Layer(screen, "SpireMendPreview");
        Paint(undo, preview, () => { if (forecast is { } value) RestPaint.Target(preview, viewport, value, heart); });
        var manager = ui.TargetManager;
        manager.NodeHovered += Hover;
        manager.NodeUnhovered += Unhover;
        manager.TargetingEnded += ClearTarget;
        undo.Remember(manager, () =>
        {
            manager.NodeHovered -= Hover;
            manager.NodeUnhovered -= Unhover;
            manager.TargetingEnded -= ClearTarget;
        });
        undo.Remember(room, ClearTarget);
    }

    private void Hover(Node node)
    {
        try
        {
            if (mend?.Executing != true) return;
            ClearTarget();
            var player = node switch
            {
                NRestSiteCharacter character => character.Player,
                NMultiplayerPlayerState state => state.Player,
                _ => null
            };
            if (player == null || LocalContext.IsMe(player)) return;
            target = room.GetCharacterForPlayer(player);
            if (target == null) return;
            reticle = target.GetNodeOrNull<Control>("ControlRoot/SelectionReticle");
            if (reticle != null) { reticleVisible = reticle.Visible; reticle.Hide(); }
            UpdateTarget();
        }
        catch (Exception error) { RestPatch.RestoreRoom(undo, error); }
    }

    private void UpdateTarget()
    {
        var player = target!.Player;
        var creature = player.Creature;
        var box = target.Hitbox;
        var transform = preview.GetGlobalTransform().AffineInverse() * box.GetGlobalTransform();
        var rect = (transform * new Rect2(Vector2.Zero, box.Size)).Abs().Grow(6);
        if (forecast is not { } value || value.Hp != creature.CurrentHp || value.Max != creature.MaxHp)
        {
            var name = PlatformUtil.GetPlayerNameRaw(RunManager.Instance.NetService.Platform, player.NetId);
            int after = RestLayout.AfterHeal(creature.CurrentHp, creature.MaxHp, MendRestSiteOption.GetHealAmount(player));
            forecast = new(player, name, player.Character.Title.GetFormattedText(), creature.CurrentHp, after, creature.MaxHp, rect);
            RedrawTeam();
        }
        else if (rect != value.Bounds)
        {
            forecast = value with { Bounds = rect };
            preview.QueueRedraw();
        }
    }

    private void Unhover(Node node) => ClearTarget();

    private void ClearTarget()
    {
        if (GodotObject.IsInstanceValid(reticle)) reticle!.Visible = reticleVisible;
        reticle = null;
        target = null;
        if (forecast == null) return;
        forecast = null;
        RedrawTeam();
    }

    private void RedrawTeam()
    {
        if (GodotObject.IsInstanceValid(preview)) preview.QueueRedraw();
        foreach (var state in team)
            if (GodotObject.IsInstanceValid(state)) state.QueueRedraw();
    }
}

internal sealed record RestTarget(Player Player, string Name, string Character, int Hp, int After, int Max, Rect2 Bounds);
