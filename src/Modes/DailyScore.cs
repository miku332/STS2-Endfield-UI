using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.DailyRun;

namespace SpireSelect.Modes;

internal readonly record struct DailyScore(string Rank, string Name, string Floor, string Badges, string Time, bool Won, bool Local)
{
    private static readonly System.Reflection.FieldInfo LocalField = AccessTools.Field(typeof(NDailyRunLeaderboardRow), "_isYou")
        ?? throw new MissingFieldException("Daily rank");

    public static void Read(VBoxContainer scores, List<DailyScore> rows)
    {
        rows.Clear();
        foreach (var row in scores.GetChildren().OfType<NDailyRunLeaderboardRow>())
        {
            if (row.IsQueuedForDeletion() || !row.Visible) continue;
            string Field(string key) => row.GetNode<Label>("%" + key).Text.Trim();
            rows.Add(new(Field("Rank"), Field("Name"), Field("Floor"), Field("Badges"), Field("Time"),
                row.GetNode<Control>("%Tick").Visible, LocalField.GetValue(row) is true));
        }
        if (rows.Count > 10) throw new InvalidOperationException("Unsupported leaderboard size");
    }
}
