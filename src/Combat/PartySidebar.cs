using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using static SpireSelect.UiTheme;

namespace SpireSelect.Combat;

[HarmonyPatch(typeof(NMultiplayerPlayerState), nameof(NMultiplayerPlayerState._Ready))]
internal static class PartySidebarPatch
{
    internal const string Marker = "spire_party_sidebar";
    public static readonly Vector2 Bounds = new(282, 77);
    public const int HealthWidth = 204;
    public const int RowHeight = 79;

    private static void Postfix(NMultiplayerPlayerState __instance)
    {
        var language = LocManager.Instance?.Language;
        if (language is not ("zhs" or "eng") || __instance.GetParent() is not NMultiplayerPlayerStateContainer ||
            __instance.HasMeta(Marker)) return;
        CombatPatch.Mount(__instance, view => view.PartyRow(__instance, language == "zhs"));
    }
}

internal sealed partial class CombatView
{
    public void PartyRow(NMultiplayerPlayerState row, bool zh)
    {
        var bar = Need<NHealthBar>(row, "%HealthBar");
        var icon = Need<TextureRect>(row, "%CharacterIcon");
        var nameplate = Need<Label>(row, "%NameplateLabel");
        var info = Need<HBoxContainer>(row, "TopInfoContainer");
        var reticle = Need<NSelectionReticle>(row, "%SelectionReticle");
        var hit = row.Hitbox;
        bool self = LocalContext.IsMe(row.Player), active = false;
        var minimum = row.CustomMinimumSize;
        restore.Remember(row, () => row.CustomMinimumSize = minimum);
        row.CustomMinimumSize = new(minimum.X, PartySidebarPatch.RowHeight);
        restore.Geometry(icon);
        icon.Position = new(11, 14);
        if (icon.GetNodeOrNull<NMultiplayerNetworkProblemIndicator>("NetworkProblemIndicator") is { } badge)
            NetworkBadge(badge);
        restore.Geometry(bar);
        bar.Position = new(68, 45);
        HealthTrack(bar, row.Player.Creature, PartySidebarPatch.HealthWidth);
        restore.Geometry(info);
        info.Position = new(69, 6);
        info.Size = new(202, 32);
        var clip = nameplate.ClipText;
        var flags = nameplate.SizeFlagsHorizontal;
        restore.Remember(nameplate, () => { nameplate.ClipText = clip; nameplate.SizeFlagsHorizontal = flags; });
        nameplate.ClipText = true;
        nameplate.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        // The HBox reserves space for the actual star, energy, hand and location icons.
        ReplaceText(nameplate, layer =>
        {
            float space = Math.Max(1, nameplate.Size.X - (self ? 49 : 3));
            layer.Text(nameplate.Text, 0, 16, space, 20, Shared.Bold, Colors.White);
            if (!self) return;
            float end = Math.Min(space, Shared.Bold.GetStringSize(nameplate.Text, fontSize: 20).X) + 7;
            layer.DrawRect(new(end, 5, 37, 22), KeyFill);
            layer.Text(zh ? "你" : "YOU", end, 16, 37, 14, zh ? Shared.Bold : Shared.Number, Paper, HorizontalAlignment.Center);
        });
        foreach (string key in new[] { "Energy", "Star", "Card" })
        {
            var group = Need<Control>(row, $"%{key}CountContainer");
            var image = Need<Control>(group, key == "Card" ? "TinyCard" : "Image");
            var count = Need<Label>(group, key + "Count");
            var min = group.CustomMinimumSize;
            restore.Remember(group, () => group.CustomMinimumSize = min);
            group.CustomMinimumSize = new(46, 28);
            restore.Geometry(image);
            image.OffsetRight = -22;
            ReplaceText(count, c => c.Text(count.Text, 24, 15, 22, 18, Shared.Number,
                AmountColor(count), HorizontalAlignment.Center));
        }
        // Keep the game's focus/targeting signals and avatar indicators. Its deferred resize
        // otherwise makes the hit area depend on the player's maximum HP and name length.
        restore.Geometry(hit);
        // OnSelect animates its alpha back to one. Hide the corners, not the selection state.
        bool visible = reticle.Visible;
        restore.Remember(reticle, () => reticle.Visible = visible);
        reticle.Hide();
        var bounds = PartySidebarPatch.Bounds;
        void FitHit() { if (!hit.Size.IsEqualApprox(bounds)) hit.Size = bounds; }
        hit.Resized += FitHit;
        restore.Remember(hit, () => hit.Resized -= FitHit);
        FitHit();
        Paint(row, () =>
        {
            row.Cut(new(Vector2.Zero, bounds), active ? new Color("292a28") : new Color(Bar, .93f));
            if (active) row.DrawRect(new(0, 0, 5, bounds.Y), Yellow);
        });
        var tree = row.GetTree();
        void Refresh()
        {
            if (!row.IsVisibleInTree()) return;
            bool next = reticle.IsSelected;
            if (next == active) return;
            active = next;
            row.QueueRedraw();
        }
        var tick = Guarded(Refresh);
        tree.ProcessFrame += tick;
        restore.Remember(tree, () => tree.ProcessFrame -= tick);
        row.SetMeta(PartySidebarPatch.Marker, true);
        restore.Remember(row, () => row.RemoveMeta(PartySidebarPatch.Marker));
    }

    private void NetworkBadge(NMultiplayerNetworkProblemIndicator badge)
    {
        // The game uses the indicator's own texture for its pulse and Modulate for fading.
        var texture = badge.Texture;
        var color = badge.SelfModulate;
        var filter = badge.TextureFilter;
        restore.Geometry(badge);
        restore.Remember(badge, () =>
        {
            badge.Texture = texture;
            badge.SelfModulate = color;
            badge.TextureFilter = filter;
        });
        badge.Texture = Shared.NetworkLink;
        badge.SelfModulate = Colors.White;
        badge.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;
        badge.Position = new(34, -12);
        badge.Size = new(24, 24);
    }
}
