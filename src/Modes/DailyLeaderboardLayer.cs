using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.DailyRun;
using SpireSelect.MainMenu;
using static SpireSelect.UiTheme;

namespace SpireSelect.Modes;

// Reuses the leaderboard's native query and input controls while replacing only its presentation.
internal sealed class DailyLeaderboardLayer : IDisposable
{
    private readonly Control host, canvas;
    private readonly NDailyRunLeaderboard board;
    private readonly Control? banner;
    private readonly bool bannerVisible;
    private readonly VBoxContainer scores;
    private readonly NGlobalRankTickbox global;
    private readonly RichTextLabel fetching;
    private readonly Label empty, noFriends, dayLabel;
    private readonly Control day;
    private readonly NButton[] arrows;
    private readonly bool zh;
    private readonly Restore restore = new();
    private readonly List<DailyScore> rows = [];
    private Vector2 bounds;
    private int lastHash;
    private NButton? hot;
    private bool disposed, dirty = true, directional;
    private readonly UiTheme theme = UiTheme.Shared;
    private MenuLayout layout;

    private DailyLeaderboardLayer(Control host, NDailyRunLeaderboard board, bool zh)
    {
        this.host = host; this.board = board; this.zh = zh;
        banner = host.GetNodeOrNull<Control>("%Banner");
        bannerVisible = banner?.Visible ?? false;
        if (banner != null) restore.Remember(banner, () => banner.Visible = bannerVisible);
        scores = board.GetNodeOrNull<VBoxContainer>("%ScoreContainer") ?? board.GetNode<VBoxContainer>("%LeaderboardScoreContainer");
        fetching = board.GetNode<RichTextLabel>("%LoadingText");
        empty = board.GetNode<Label>("%NoScoresIndicator");
        noFriends = board.GetNode<Label>("%NoFriendsIndicator");
        global = board.GetNode<NGlobalRankTickbox>("%GlobalTickbox");
        day = board.GetNode<Control>("DayPaginator");
        dayLabel = day.GetNode<Label>("LabelContainer/Mask/Label");
        arrows = [day.GetNode<NButton>("LeftArrow"), day.GetNode<NButton>("RightArrow"),
            board.GetNode<NButton>("%LeftArrow"), board.GetNode<NButton>("%RightArrow")];
        canvas = new Control { Name = "SpireDailyLeaderboard", MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        host.AddChild(canvas); host.MoveChild(canvas, host.GetChildCount() - 1);
        canvas.Draw += Draw;
        restore.Fade(board);
        void Branch(Control node, Control.MouseBehaviorRecursiveEnum behavior)
        {
            var previous=node.MouseBehaviorRecursive;
            restore.Remember(node,()=>node.MouseBehaviorRecursive=previous);
            node.MouseBehaviorRecursive=behavior;
        }
        Branch(board,Control.MouseBehaviorRecursiveEnum.Disabled);
        Branch(global,Control.MouseBehaviorRecursiveEnum.Enabled);
        Branch(day,Control.MouseBehaviorRecursiveEnum.Enabled);
        Branch(arrows[2],Control.MouseBehaviorRecursiveEnum.Enabled);
        Branch(arrows[3],Control.MouseBehaviorRecursiveEnum.Enabled);
        restore.Remember(scores, () => scores.ChildOrderChanged -= Invalidate);
        scores.ChildOrderChanged += Invalidate;
        foreach (Control node in new Control[] { global, day }.Concat(arrows)) restore.Geometry(node);
        host.TreeExiting += Dispose;
        restore.Remember(host, () => host.TreeExiting -= Dispose);
        var tree = host.GetTree(); tree.ProcessFrame += Update;
        restore.Remember(tree, () => tree.ProcessFrame -= Update);
    }

    public static DailyLeaderboardLayer Attach(Control host, NDailyRunLeaderboard board, bool zh) =>
        new(host, board, zh);

    private void Invalidate() => dirty = true;

    private DailyResultLayout Page => new(layout);
    private Rect2 ArrowBox(int index) => index < 2 ? Page.DayArrow(index == 1) : Page.PageArrow(index == 3);
    private bool CanToggle => !fetching.Visible && global.IsVisibleInTree() && global.IsEnabled;

    private void Update()
    {
        if (disposed || !host.IsVisibleInTree()) return;
        try
        {
            if (host.Size.X < 1 || host.Size.Y < 1) return;
            if (!board.IsVisibleInTree())
            {
                if (canvas.Visible) canvas.Hide();
                return;
            }
            bool resized = bounds != host.Size;
            if (resized)
            {
                bounds = host.Size;
                layout = new MenuLayout(bounds.X, bounds.Y);
                canvas.Size = new(layout.Width, layout.Height);
                canvas.Scale = Vector2.One * layout.Scale;
            }
            if (!canvas.Visible) { canvas.Show(); canvas.QueueRedraw(); }
            if (dirty) { DailyScore.Read(scores, rows); dirty = false; }
            directional = NControllerManager.Instance?.IsUsingDirectionalNavigation == true;
            bool blocked = NModalContainer.Instance?.OpenModal != null;
            // The game animates this native panel from transparent when opening the results tab.
            // Keep its visuals hidden because the replacement layer draws the same live data.
            if (board.Modulate.A != 0) board.Modulate = new Color(board.Modulate, 0);
            if (board.Visible && banner?.Visible == true) banner.Hide();
            var mouse = blocked ? new Vector2(-1,-1) : canvas.GetLocalMousePosition();
            hot = null;
            for (int i=0;i<arrows.Length;i++)
            {
                var b = ArrowBox(i);
                if (arrows[i].IsVisibleInTree() && ModeLayout.Highlighted(b, mouse, directional, arrows[i].HasFocus(), arrows[i].IsEnabled)) hot=arrows[i];
            }
            if (CanToggle && ModeLayout.Highlighted(Page.Global, mouse, directional, global.HasFocus(), global.IsEnabled)) hot=global;
            var hash = new HashCode();
            hash.Add(host.Size); hash.Add(rows.Count); hash.Add(fetching.Visible); hash.Add(fetching.Text);
            hash.Add(global.IsTicked); hash.Add(global.Visible); hash.Add(global.IsEnabled);
            hash.Add(day.Visible); hash.Add(empty.Text); hash.Add(noFriends.Text);
            foreach (var arrow in arrows) { hash.Add(arrow.Visible); hash.Add(arrow.IsEnabled); }
            hash.Add(empty.Visible); hash.Add(noFriends.Visible); hash.Add(hot); hash.Add(dayLabel.Text);
            foreach (var row in rows) hash.Add(row);
            int key = hash.ToHashCode();
            if (resized || key != lastHash) canvas.QueueRedraw();
            lastHash = key;
            Fit(global, Page.Global);
            if (day.IsVisibleInTree()) Fit(day, Page.Day);
            for (int i=0;i<arrows.Length;i++) if (arrows[i].IsVisibleInTree()) Fit(arrows[i], ArrowBox(i));
        }
        catch (Exception error) { GD.PushWarning($"[Endfield-UI] Daily leaderboard retained: {error.GetType().Name}"); Dispose(); }
    }

    private void Fit(Control node, Rect2 box)
    {
        var size = box.Size * layout.Scale;
        var position = host.GetGlobalTransform() * (box.Position * layout.Scale);
        var local = node.GetParent<Control>().GetGlobalTransform().AffineInverse() * position;
        if (!node.Size.IsEqualApprox(size)) node.Size = size;
        if (!node.Position.IsEqualApprox(local)) node.Position = local;
    }

    private void Draw()
    {
        if (disposed || !canvas.Visible || !host.IsVisibleInTree() || !board.Visible) return;
        try
        {
            var b = Page.Board;
            canvas.DrawRect(b, new Color(Sheet, .96f));
            canvas.DrawRect(new(b.Position, new(b.Size.X,4)), Ink);
            float x=b.Position.X, y=b.Position.Y;
            canvas.Text(zh ? "每日挑战排行榜" : "Leaderboard",x,y+40,470,33,theme.Bold);
            canvas.Text("// DAILY LEADERBOARD",x+(zh?270:290),y+42,330,15,theme.Label,Muted);
            if (day.IsVisibleInTree()) canvas.Text(dayLabel.Text, Page.Day.Position.X + 48, Page.Day.GetCenter().Y, Page.Day.Size.X - 96, 20, theme.Body, Ink, HorizontalAlignment.Center);
            var g = Page.Global;
            bool enabled=CanToggle; var ink=enabled?Ink:Muted;
            if(enabled && hot==global) canvas.Cut(g,Yellow);
            var check=new Vector2(g.Position.X+26,y+27);
            canvas.CheckBoxFrame(new(check - new Vector2(13, 13), new(26, 26)), ink, global.IsTicked);
            if(global.IsTicked) canvas.Check(check,Paper);
            canvas.Text(zh?"全球排名":"Global ranking",check.X+24,y+27,g.End.X-check.X-28,20,theme.Bold,ink);
            var table = Page.Table;
            canvas.DrawRect(table, Bar);
            float[] widths=[.12f,.42f,.16f,.14f,.16f];
            string[] labels=zh?["排名","玩家","楼层","徽章","用时"]:["Rank","Player","Floor","Badges","Time"];
            float left=table.Position.X;
            for(int i=0;i<labels.Length;i++)
            {
                float w=table.Size.X*widths[i]; canvas.Text(labels[i],left+8,table.GetCenter().Y,w-16,18,theme.Bold,Paper,i==1?HorizontalAlignment.Left:HorizontalAlignment.Center); left+=w;
            }
            if(fetching.Visible || rows.Count==0)
            {
                string status=fetching.Visible?fetching.GetParsedText():noFriends.Visible?noFriends.Text:empty.Visible?empty.Text:"";
                if(string.IsNullOrWhiteSpace(status))status=zh?"暂无排名":"No scores";
                canvas.Text(status,x+20,table.End.Y+286,table.Size.X-40,24,theme.Body,Muted,HorizontalAlignment.Center);
            }
            else for(int i=0;i<rows.Count;i++)
            {
                var r = rows[i];
                var row = Page.Row(i);
                float cy = row.GetCenter().Y, leftX = row.Position.X;
                if(r.Local || i%2==0)canvas.DrawRect(row,r.Local?Yellow:Raised);
                string[] values=[r.Rank.PadLeft(2,'0'),r.Name,r.Floor,r.Badges,r.Time];
                for(int c=0;c<values.Length;c++)
                {
                    float w = table.Size.X * widths[c];
                    bool player = c == 1;
                    canvas.Text(values[c], leftX + 8, cy, w - 16, player ? Page.NameSize : 26,
                        player ? theme.Body : theme.Number, Ink, player ? HorizontalAlignment.Left : HorizontalAlignment.Center);
                    leftX += w;
                }
                if(r.Won)
                {
                    float floorCenter = row.Position.X + table.Size.X * .62f;
                    float mark = floorCenter + theme.Number.GetStringSize(r.Floor, fontSize: 26).X / 2 + 8;
                    canvas.DrawPolyline([new(mark-5,cy),new(mark,cy+5),new(mark+9,cy-6)],Muted,2,true);
                }
                canvas.DrawLine(new(row.Position.X,row.End.Y),row.End,i==rows.Count-1?Ink:Rule,i==rows.Count-1?2:1);
            }
            if (arrows[2].IsVisibleInTree() || arrows[3].IsVisibleInTree())
            {
                var p = Page.PageArrow(false);
                var cpos = Page.PageArrow(true);
                if (arrows[2].IsVisibleInTree())
                {
                    canvas.Cut(new(p.Position,new(66,46)),arrows[2].IsEnabled?Chip:Recess);
                    canvas.Text("‹",p.Position.X,p.GetCenter().Y,66,30,theme.Bold,Ink,HorizontalAlignment.Center);
                }
                if (arrows[3].IsVisibleInTree())
                {
                    canvas.Cut(new(cpos.Position,new(66,46)),arrows[3].IsEnabled?Yellow:Chip);
                    canvas.Text("›",cpos.Position.X,cpos.GetCenter().Y,66,30,theme.Bold,Ink,HorizontalAlignment.Center);
                }
                if(rows.Count>0)canvas.Text($"{rows[0].Rank.PadLeft(2,'0')} – {rows[^1].Rank.PadLeft(2,'0')}",p.End.X+8,p.GetCenter().Y,120,22,theme.Number,Ink,HorizontalAlignment.Center);
            }
            canvas.DrawLine(new(b.Position.X,b.End.Y-4),new(b.End.X,b.End.Y-4),Ink,2);
        }
        catch(Exception error){GD.PushWarning($"[Endfield-UI] Daily leaderboard draw failed: {error.GetType().Name}");Dispose();}
    }

    public void Dispose()
    {
        if(disposed)return;disposed=true;restore.Dispose();
        if(GodotObject.IsInstanceValid(canvas)){canvas.Draw-=Draw;canvas.QueueFree();}
    }
}
