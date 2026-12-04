using System.Collections.Generic;

// ★ NEW file
// QuestLog: remembers the quests between scenes. "static" = one copy, not on any GameObject.
// The QuestPanel reads it and draws it on screen.
public static class QuestLog                                          // ★ NEW
{                                                                     // ★ NEW
    public static string mainQuest = "";                              // ★ NEW: the one ★ quest, replaced on each scene start
    public static List<string> active = new List<string>();           // ★ NEW: side quests still to do
    public static List<string> justCompleted = new List<string>();    // ★ NEW: finished, waiting for the panel to show "Done!"
    static HashSet<string> completed = new HashSet<string>();         // ★ NEW: never let a finished quest come back

    // Starts a quest. Ignores it if it's already active or was already finished.
    public static void Add(string q)                                  // ★ NEW
    {                                                                 // ★ NEW
        if (string.IsNullOrEmpty(q)) return;                          // ★ NEW
        if (active.Contains(q) || completed.Contains(q)) return;      // ★ NEW
        active.Add(q);                                                // ★ NEW
    }                                                                 // ★ NEW

    // Finishes a quest: takes it off the list and lets the panel show "✓ Done!".
    public static void Complete(string q)                             // ★ NEW
    {                                                                 // ★ NEW
        if (string.IsNullOrEmpty(q) || completed.Contains(q)) return; // ★ NEW
        completed.Add(q);                                             // ★ NEW
        active.Remove(q);                                             // ★ NEW
        justCompleted.Add(q);                                         // ★ NEW
    }                                                                 // ★ NEW

    // New game: forget everything.
    public static void Clear()                                        // ★ NEW
    {                                                                 // ★ NEW
        mainQuest = "";                                               // ★ NEW
        active.Clear();                                               // ★ NEW
        justCompleted.Clear();                                        // ★ NEW
        completed.Clear();                                            // ★ NEW
    }                                                                 // ★ NEW
}                                                                     // ★ NEW
