using System;   // ★ NEW
using TMPro;   // ★ NEW
using UnityEngine;   // ★ NEW
using UnityEngine.InputSystem;   // ★ NEW
using UnityEngine.UI;   // ★ NEW

// ★ NEW: Battle menu for the real fights: a slanted command list plus a slanted move list (same look as the lab menu).
// ★ NEW: It only shows on the player's turn. Gold = Shebu, teal = Milo.
// ★ NEW: W/S + Enter choose. E = attack, Q = move list (Q or Backspace = back), R = Sniff (Shebu) / Street Smarts (Milo).
// ★ NEW: The number keys 1-5 still work: BattleManager handles those itself.
public class BattleMenu : MonoBehaviour   // ★ NEW
{   // ★ NEW
    // ★ NEW: One row of the command list
    [Serializable]   // ★ NEW
    public class Command   // ★ NEW
    {   // ★ NEW
        public RectTransform root;  // ★ NEW: the tilted row; slides left and pops when selected
        public Image plate;         // ★ NEW: black, accent colour when selected
        public TMP_Text label;   // ★ NEW
        public TMP_Text subtitle;   // ★ NEW
        public TMP_Text key;        // ★ NEW: letter in the badge
    }   // ★ NEW

    // ★ NEW: One row of the move list
    [Serializable]   // ★ NEW
    public class MoveRow   // ★ NEW
    {   // ★ NEW
        public RectTransform root;  // ★ NEW: its x is pushed left when selected
        public Image plate;         // ★ NEW: black, accent colour when selected
        public TMP_Text number;     // ★ NEW: digit inside the cream circle
        public TMP_Text label;   // ★ NEW
        public Image[] pips;        // ★ NEW: cost pips, one per energy point
    }   // ★ NEW

    // ★ NEW: One move: its text, cost and the BattleManager method that plays it
    class Move   // ★ NEW
    {   // ★ NEW
        public string name;   // ★ NEW
        public string hint;   // ★ NEW
        public float cost;   // ★ NEW
        public string input;   // ★ NEW
        public Action use;   // ★ NEW

        public Move(string name, string hint, float cost, string input, Action use)   // ★ NEW
        {   // ★ NEW
            this.name = name;   // ★ NEW
            this.hint = hint;   // ★ NEW
            this.cost = cost;   // ★ NEW
            this.input = input;   // ★ NEW
            this.use = use;   // ★ NEW
        }   // ★ NEW
    }   // ★ NEW

    public BattleManager battle;   // ★ NEW
    public bool hideOldMovePanel = true;   // ★ NEW: hides the old text move list while this menu is on

    [Header("Commands")]   // ★ NEW
    public GameObject commandCluster;      // ★ NEW: hidden while the move list is open
    public Command attack;                 // ★ NEW: top to bottom: attack, moves, sniff (Milo: defend), run (Milo: pass)
    public Command abilities;   // ★ NEW
    public Command sniff;   // ★ NEW
    public Command run;   // ★ NEW
    public TMP_Text commandHint;           // ★ NEW: footer; its gold rich-text colour follows the acting dog

    [Header("Move list")]   // ★ NEW
    public GameObject listPanel;           // ★ NEW: root of the whole move list
    public RectTransform slide;            // ★ NEW: red band, header, rows and hint: slides in from the right
    public float slideOffset = 800f;   // ★ NEW
    public float slideTime = 0.2f;   // ★ NEW
    public MoveRow[] rows;                 // ★ NEW: 5 rows: four moves + Pack Howl
    public float rowSpacing = 60f;   // ★ NEW
    public float[] rowStagger = { 0f, 14f, -6f, 20f, -12f };   // ★ NEW
    public float selectedJut = 30f;        // ★ NEW: selected row sticks out this far to the left
    public float selectedScale = 1.06f;   // ★ NEW
    public float popTime = 0.1f;           // ★ NEW: scale pop when the selection changes
    public TMP_Text listTitle;             // ★ NEW: ABILITIES / SKILLS
    public TMP_Text listHint;   // ★ NEW
    public Image[] energyPips;             // ★ NEW: header pips, one per energy point
    public float inputDelay = 0.3f;        // ★ NEW: keys are ignored this long after the menu comes back

    [Header("Tooltip")]   // ★ NEW
    public RectTransform tooltip;          // ★ NEW: child of the list, so it shares the tilt
    public float tooltipGap = 6f;   // ★ NEW
    public float tooltipSlideTime = 0.1f;   // ★ NEW
    public TMP_Text tipNumber;   // ★ NEW
    public TMP_Text tipName;   // ★ NEW
    public TMP_Text tipHint;   // ★ NEW
    public TMP_Text tipEnergy;   // ★ NEW
    public TMP_Text tipInput;   // ★ NEW

    [Header("Toast")]   // ★ NEW
    public TMP_Text toast;   // ★ NEW
    public float toastTime = 1.4f;   // ★ NEW

    [Header("Look")]   // ★ NEW
    public Color gold = new Color32(0xFF, 0xB6, 0x27, 0xFF);   // ★ NEW
    public Color teal = new Color32(0x3F, 0xC1, 0xC9, 0xFF);   // ★ NEW
    public Color ink = new Color32(0x14, 0x11, 0x0F, 0xFF);   // ★ NEW
    public Color cream = new Color32(0xFF, 0xF4, 0xDC, 0xFF);   // ★ NEW
    public Color grey = new Color32(0x6E, 0x6A, 0x66, 0xFF);   // ★ NEW: moves the dog can't afford

    Command[] commands;        // ★ NEW: in screen order
    Vector2[] commandHome;   // ★ NEW
    int commandIndex;   // ★ NEW
    float commandPopStart = -1f;   // ★ NEW
    string commandHintText, listHintText;   // ★ NEW

    Move[] moves = new Move[0];   // ★ NEW: the acting dog's list (+ Pack Howl when Brutus is off balance)
    Vector2[] rowHome;   // ★ NEW
    bool listOpen;   // ★ NEW
    int rowIndex;   // ★ NEW
    float slideT;              // ★ NEW: 0 hidden, 1 fully in
    float popStart = -1f;   // ★ NEW
    Vector2 tipFrom, tipTo;   // ★ NEW
    float tipStart = -1f;   // ★ NEW

    bool shown;                // ★ NEW: was the menu up last frame
    Actor themeActor;          // ★ NEW: the dog the menu is set up for
    bool themeOffBalance;   // ★ NEW
    float inputReadyAt;   // ★ NEW
    float toastUntil;   // ★ NEW
    Action pending;            // ★ NEW: a move picked last frame; played this frame so the same E press can't hit the timing bar

    bool IsMilo => battle.CurrentActor == Actor.Milo;   // ★ NEW
    Color Accent => IsMilo ? teal : gold;   // ★ NEW

    void Awake()   // ★ NEW
    {   // ★ NEW
        commands = new[] { attack, abilities, sniff, run };   // ★ NEW
        commandHome = new Vector2[commands.Length];   // ★ NEW
        for (int i = 0; i < commands.Length; i++) commandHome[i] = commands[i].root.anchoredPosition;   // ★ NEW
        commandHintText = commandHint != null ? commandHint.text : "";   // ★ NEW
        listHintText = listHint != null ? listHint.text : "";   // ★ NEW
    }   // ★ NEW

    void OnEnable()   // ★ NEW
    {   // ★ NEW
        if (hideOldMovePanel && battle.movePanel != null) battle.movePanel.SetActive(false);   // ★ NEW
        shown = false;   // ★ NEW
        listOpen = false;   // ★ NEW
        slideT = 0f;   // ★ NEW
        pending = null;   // ★ NEW
        commandCluster.SetActive(false);   // ★ NEW
        listPanel.SetActive(false);   // ★ NEW
        if (toast != null) toast.text = "";   // ★ NEW
    }   // ★ NEW

    void Update()   // ★ NEW
    {   // ★ NEW
        // ★ NEW: A move picked last frame plays now
        if (pending != null)   // ★ NEW
        {   // ★ NEW
            Action use = pending;   // ★ NEW
            pending = null;   // ★ NEW
            use();   // ★ NEW
        }   // ★ NEW

        // ★ NEW: Show on the player's turn, and while the tutorial points at the menu
        bool spotlit = battle.TutorialTarget != null && battle.TutorialTarget.transform.IsChildOf(transform);   // ★ NEW
        bool show = battle.IsPlayerTurn || spotlit;   // ★ NEW
        if (show && (!shown || battle.CurrentActor != themeActor || battle.OffBalance != themeOffBalance)) SetTurn();   // ★ NEW
        if (!show) listOpen = false;   // ★ NEW
        shown = show;   // ★ NEW

        if (toast != null) toast.alpha = Mathf.Clamp01((toastUntil - Time.unscaledTime) / 0.3f);   // ★ NEW

        // ★ NEW: Move list slides in while open, out when closed
        slideT = Mathf.MoveTowards(slideT, show && listOpen ? 1f : 0f, Time.unscaledDeltaTime / slideTime);   // ★ NEW
        commandCluster.SetActive(show && !listOpen && slideT <= 0f);   // ★ NEW
        listPanel.SetActive(slideT > 0f);   // ★ NEW
        if (show) RefreshColors();   // ★ NEW: energy changes (parry, regen) grey moves in and out
        if (slideT > 0f) AnimateList();   // ★ NEW
        if (commandCluster.activeSelf) AnimateCommands();   // ★ NEW

        // ★ NEW: Keys only on the player's turn, not while paused or in a tutorial
        Keyboard kb = Keyboard.current;   // ★ NEW
        bool canInput = battle.IsPlayerTurn && Time.timeScale > 0f && pending == null && kb != null;   // ★ NEW
        if (!canInput) inputReadyAt = Time.unscaledTime + inputDelay;   // ★ NEW
        if (!canInput || Time.unscaledTime < inputReadyAt) return;   // ★ NEW

        if (listOpen) ListInput(kb);   // ★ NEW
        else CommandInput(kb);   // ★ NEW
    }   // ★ NEW

    // ★ NEW: ---------------------------------------------------------------- turns

    // ★ NEW: Set the menu up for the acting dog (also when Pack Howl opens or closes)
    void SetTurn()   // ★ NEW
    {   // ★ NEW
        themeActor = battle.CurrentActor;   // ★ NEW
        themeOffBalance = battle.OffBalance;   // ★ NEW
        string hex = "#" + ColorUtility.ToHtmlStringRGB(Accent);   // ★ NEW
        string enemy = battle.enemy.displayName;   // ★ NEW

        // ★ NEW: Move list for this dog
        if (IsMilo)   // ★ NEW
        {   // ★ NEW
            moves = new[]   // ★ NEW
            {   // ★ NEW
                new Move("SNARL", "Loud. Big hit if " + enemy + " is weak to Loud.", battle.snarlCost, "TIMED: E", battle.UseSnarl),   // ★ NEW
                new Move("STREET SMARTS", enemy + " must go for Milo. His hit is halved.", battle.streetSmartsCost, "AUTO", battle.UseStreetSmarts),   // ★ NEW
                new Move("TAIL WAG", "Gentle. Big hit if " + enemy + " is weak to Gentle.", battle.tailWagCost, "TIMED: E", battle.UseTailWag),   // ★ NEW
                new Move("PASS", "Milo waits and watches.", 0f, "AUTO", battle.UsePass),   // ★ NEW
            };   // ★ NEW
        }   // ★ NEW
        else   // ★ NEW
        {   // ★ NEW
            moves = new[]   // ★ NEW
            {   // ★ NEW
                new Move("BARK", "Loud. Big hit if " + enemy + " is weak to Loud.", BattleManager.BarkCost, "TIMED: E", battle.UseBark),   // ★ NEW
                new Move("HOLD GROUND", "Firm. Big hit if " + enemy + " is weak to Firm.", BattleManager.HoldGroundCost, "TIMED: E", battle.UseHoldGround),   // ★ NEW
                new Move("PLAY BOW", "Gentle. Big hit if " + enemy + " is weak to Gentle.", BattleManager.PlayBowCost, "TIMED: E", battle.UsePlayBow),   // ★ NEW
                new Move("SNIFF", "Shows " + enemy + "'s mood. Doesn't end your turn.", 0f, "AUTO", battle.UseSniff),   // ★ NEW
            };   // ★ NEW
        }   // ★ NEW
        if (battle.OffBalance)   // ★ NEW
        {   // ★ NEW
            Array.Resize(ref moves, moves.Length + 1);   // ★ NEW
            moves[moves.Length - 1] = new Move("PACK HOWL", enemy + " is off balance! The pack howls.", 0f, "AUTO", battle.UsePackHowl);   // ★ NEW
        }   // ★ NEW
        rowIndex = battle.OffBalance ? moves.Length - 1 : 0;   // ★ NEW: pick the row before anything reads it (the list can shrink after Pack Howl)

        // ★ NEW: Command rows: attack, moves, sniff / defend, run / pass
        if (IsMilo)   // ★ NEW
        {   // ★ NEW
            SetCommand(attack, "E", "ATTACK", "Snarl: " + battle.snarlCost + " EN");   // ★ NEW
            SetCommand(abilities, "Q", "SKILLS", battle.OffBalance ? "PACK HOWL ready!" : "All of Milo's moves");   // ★ NEW
            SetCommand(sniff, "R", "DEFEND", "Street Smarts: " + battle.streetSmartsCost + " EN");   // ★ NEW
            SetCommand(run, "4", "PASS", "Give the turn back");   // ★ NEW
        }   // ★ NEW
        else   // ★ NEW
        {   // ★ NEW
            SetCommand(attack, "E", "ATTACK", "Bark: " + BattleManager.BarkCost + " EN");   // ★ NEW
            SetCommand(abilities, "Q", "ABILITIES", battle.OffBalance ? "PACK HOWL ready!" : "All your moves");   // ★ NEW
            SetCommand(sniff, "R", "SNIFF", "Read the mood: free");   // ★ NEW
            SetCommand(run, "", "RUN", "Can't run!");   // ★ NEW
        }   // ★ NEW
        if (commandHint != null) commandHint.text = commandHintText.Replace("#FFB627", hex);   // ★ NEW
        Highlight(0);   // ★ NEW

        // ★ NEW: Lay out the move rows, centred on the list
        rowHome = new Vector2[rows.Length];   // ★ NEW
        float top = (moves.Length - 1) * 0.5f * rowSpacing;   // ★ NEW
        for (int i = 0; i < rows.Length; i++)   // ★ NEW
        {   // ★ NEW
            bool on = i < moves.Length;   // ★ NEW
            rows[i].root.gameObject.SetActive(on);   // ★ NEW
            float x = i < rowStagger.Length ? rowStagger[i] : 0f;   // ★ NEW
            rowHome[i] = new Vector2(x, top - i * rowSpacing);   // ★ NEW
            rows[i].root.anchoredPosition = rowHome[i];   // ★ NEW
            if (!on) continue;   // ★ NEW
            rows[i].number.text = (i + 1).ToString();   // ★ NEW
            rows[i].label.text = moves[i].name;   // ★ NEW
            for (int p = 0; p < rows[i].pips.Length; p++) rows[i].pips[p].gameObject.SetActive(p < moves[i].cost);   // ★ NEW
        }   // ★ NEW
        if (listTitle != null) listTitle.text = IsMilo ? "SKILLS" : "ABILITIES";   // ★ NEW
        if (listHint != null) listHint.text = listHintText.Replace("#FFB627", hex).Replace("1-8", "1-" + moves.Length);   // ★ NEW

        // ★ NEW: Back to the command list, Pack Howl pre-picked when it's open
        listOpen = false;   // ★ NEW
        RefreshRows();   // ★ NEW
        tooltip.anchoredPosition = tipFrom = tipTo;   // ★ NEW: no slide on the first show
        inputReadyAt = Time.unscaledTime + inputDelay;   // ★ NEW
    }   // ★ NEW

    void SetCommand(Command c, string key, string label, string subtitle)   // ★ NEW
    {   // ★ NEW
        if (c.key != null) c.key.text = key;   // ★ NEW
        c.label.text = label;   // ★ NEW
        c.subtitle.text = subtitle;   // ★ NEW
    }   // ★ NEW

    // ★ NEW: ---------------------------------------------------------------- commands

    void CommandInput(Keyboard kb)   // ★ NEW
    {   // ★ NEW
        int count = commands.Length;   // ★ NEW
        if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Highlight((commandIndex + count - 1) % count);   // ★ NEW
        else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Highlight((commandIndex + 1) % count);   // ★ NEW
        else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) UseCommand(commandIndex);   // ★ NEW
        else if (kb.eKey.wasPressedThisFrame) UseCommand(0);   // ★ NEW
        else if (kb.qKey.wasPressedThisFrame) UseCommand(1);   // ★ NEW
        else if (kb.rKey.wasPressedThisFrame) UseCommand(2);   // ★ NEW
    }   // ★ NEW

    // ★ NEW: Shebu: 0 attack (Bark), 1 abilities, 2 sniff, 3 run (blocked)
    // ★ NEW: Milo:  0 attack (Snarl), 1 skills, 2 defend (Street Smarts), 3 pass
    void UseCommand(int index)   // ★ NEW
    {   // ★ NEW
        Highlight(index);   // ★ NEW
        if (index == 1)   // ★ NEW
        {   // ★ NEW
            listOpen = true;   // ★ NEW
            RefreshRows();   // ★ NEW
            return;   // ★ NEW
        }   // ★ NEW
        if (index == 0) TryMove(0);   // ★ NEW
        else if (index == 2) TryMove(IsMilo ? 1 : 3);   // ★ NEW
        else if (IsMilo) TryMove(3);   // ★ NEW
        else Toast("Can't run! This one you have to face.");   // ★ NEW
    }   // ★ NEW

    // ★ NEW: Selected command: accent plate, ink text. The rest: ink plate, cream text. Too expensive = grey.
    void Highlight(int index)   // ★ NEW
    {   // ★ NEW
        commandIndex = index;   // ★ NEW
        commandPopStart = Time.unscaledTime;   // ★ NEW
        RefreshColors();   // ★ NEW
    }   // ★ NEW

    // ★ NEW: Same jut and pop as the move rows
    void AnimateCommands()   // ★ NEW
    {   // ★ NEW
        float u = Mathf.Clamp01((Time.unscaledTime - commandPopStart) / popTime);   // ★ NEW
        float bump = Mathf.Sin(u * Mathf.PI);   // ★ NEW
        float follow = 1f - Mathf.Exp(-30f * Time.unscaledDeltaTime);   // ★ NEW
        for (int i = 0; i < commands.Length; i++)   // ★ NEW
        {   // ★ NEW
            bool on = i == commandIndex;   // ★ NEW
            RectTransform r = commands[i].root;   // ★ NEW
            float x = Mathf.Lerp(r.anchoredPosition.x, commandHome[i].x - (on ? selectedJut : 0f), follow);   // ★ NEW
            r.anchoredPosition = new Vector2(x, commandHome[i].y);   // ★ NEW
            r.localScale = Vector3.one * (on ? Mathf.Lerp(1f, selectedScale, u) + 0.06f * bump : 1f);   // ★ NEW
        }   // ★ NEW
    }   // ★ NEW

    // ★ NEW: ---------------------------------------------------------------- move list

    void ListInput(Keyboard kb)   // ★ NEW
    {   // ★ NEW
        int count = moves.Length;   // ★ NEW
        if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)   // ★ NEW
        {   // ★ NEW
            rowIndex = (rowIndex + count - 1) % count;   // ★ NEW
            RefreshRows();   // ★ NEW
        }   // ★ NEW
        else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)   // ★ NEW
        {   // ★ NEW
            rowIndex = (rowIndex + 1) % count;   // ★ NEW
            RefreshRows();   // ★ NEW
        }   // ★ NEW
        else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) TryMove(rowIndex);   // ★ NEW
        else if (kb.qKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) listOpen = false;   // ★ NEW: back to the commands
    }   // ★ NEW

    // ★ NEW: Play a move next frame, if the dog can afford it
    void TryMove(int index)   // ★ NEW
    {   // ★ NEW
        Move m = moves[index];   // ★ NEW
        if (m.cost > battle.energy)   // ★ NEW
        {   // ★ NEW
            Toast("Not enough energy!");   // ★ NEW
            return;   // ★ NEW
        }   // ★ NEW
        listOpen = false;   // ★ NEW
        pending = m.use;   // ★ NEW
    }   // ★ NEW

    // ★ NEW: Selected row: accent plate, ink text. The tooltip shows that move next to it.
    void RefreshRows()   // ★ NEW
    {   // ★ NEW
        rows[rowIndex].root.SetAsLastSibling();   // ★ NEW: drawn over its neighbours
        tooltip.SetAsLastSibling();   // ★ NEW

        Move m = moves[rowIndex];   // ★ NEW
        tipNumber.text = (rowIndex + 1).ToString();   // ★ NEW
        tipName.text = m.name;   // ★ NEW
        tipHint.text = m.hint;   // ★ NEW
        tipInput.text = m.input;   // ★ NEW
        popStart = Time.unscaledTime;   // ★ NEW

        // ★ NEW: Right edge of the tooltip sits tooltipGap left of the selected (jutted) row
        Vector2 home = rowHome[rowIndex];   // ★ NEW
        float x = home.x - selectedJut - rows[rowIndex].root.rect.width * 0.5f * selectedScale - tooltipGap - tooltip.rect.width * 0.5f;   // ★ NEW
        tipFrom = tooltip.anchoredPosition;   // ★ NEW
        tipTo = new Vector2(x, home.y);   // ★ NEW
        tipStart = Time.unscaledTime;   // ★ NEW
        RefreshColors();   // ★ NEW
    }   // ★ NEW

    // ★ NEW: Colours for commands, rows, pips and the tooltip. Runs every frame so energy changes show at once.
    void RefreshColors()   // ★ NEW
    {   // ★ NEW
        Color accent = Accent;   // ★ NEW

        for (int i = 0; i < commands.Length; i++)   // ★ NEW
        {   // ★ NEW
            bool on = i == commandIndex;   // ★ NEW
            bool usable = CommandUsable(i);   // ★ NEW
            Command c = commands[i];   // ★ NEW
            c.plate.color = on ? (usable ? accent : grey) : ink;   // ★ NEW
            c.label.color = on ? ink : (usable ? cream : grey);   // ★ NEW
            Color sub = c.label.color;   // ★ NEW
            sub.a = 0.75f;   // ★ NEW
            c.subtitle.color = sub;   // ★ NEW
        }   // ★ NEW

        for (int i = 0; i < rows.Length && i < moves.Length; i++)   // ★ NEW
        {   // ★ NEW
            bool on = i == rowIndex;   // ★ NEW
            bool usable = moves[i].cost <= battle.energy;   // ★ NEW
            rows[i].plate.color = on ? (usable ? accent : grey) : ink;   // ★ NEW
            rows[i].label.color = on ? ink : (usable ? cream : grey);   // ★ NEW
            foreach (Image pip in rows[i].pips) pip.color = on ? ink : (usable ? accent : grey);   // ★ NEW
        }   // ★ NEW

        if (moves.Length > 0)   // ★ NEW
        {   // ★ NEW
            Move m = moves[rowIndex];   // ★ NEW
            bool canPay = m.cost <= battle.energy;   // ★ NEW
            tipEnergy.text = m.cost <= 0f ? "FREE" : (canPay ? m.cost + " ENERGY" : "NEED " + m.cost);   // ★ NEW
            tipEnergy.color = canPay ? accent : grey;   // ★ NEW
        }   // ★ NEW
        if (listTitle != null) listTitle.color = accent;   // ★ NEW

        // ★ NEW: Header pips: one per point of max energy, lit up to the current energy
        for (int i = 0; i < energyPips.Length; i++)   // ★ NEW
        {   // ★ NEW
            energyPips[i].gameObject.SetActive(i < battle.maxEnergy);   // ★ NEW
            energyPips[i].color = i < battle.energy ? accent : new Color(cream.r, cream.g, cream.b, 0.25f);   // ★ NEW
        }   // ★ NEW
    }   // ★ NEW

    bool CommandUsable(int index)   // ★ NEW
    {   // ★ NEW
        if (index == 0) return moves.Length > 0 && moves[0].cost <= battle.energy;   // ★ NEW: attack
        if (index == 2 && IsMilo) return moves.Length > 1 && moves[1].cost <= battle.energy;   // ★ NEW: Street Smarts
        if (index == 3 && !IsMilo) return false;   // ★ NEW: can't run from a story fight
        return true;   // ★ NEW
    }   // ★ NEW

    // ★ NEW: Slide, selected row jut and the selection pop
    void AnimateList()   // ★ NEW
    {   // ★ NEW
        float e = slideT * slideT * (3f - 2f * slideT);   // ★ NEW
        slide.anchoredPosition = new Vector2((1f - e) * slideOffset, 0f);   // ★ NEW
        float u = Mathf.Clamp01((Time.unscaledTime - popStart) / popTime);   // ★ NEW
        float bump = Mathf.Sin(u * Mathf.PI);   // ★ NEW

        // ★ NEW: Tooltip slides to the selected row, easing out
        float k = Mathf.Clamp01((Time.unscaledTime - tipStart) / tooltipSlideTime);   // ★ NEW
        tooltip.anchoredPosition = Vector2.Lerp(tipFrom, tipTo, 1f - (1f - k) * (1f - k));   // ★ NEW

        float follow = 1f - Mathf.Exp(-30f * Time.unscaledDeltaTime);   // ★ NEW
        for (int i = 0; i < rows.Length; i++)   // ★ NEW
        {   // ★ NEW
            if (!rows[i].root.gameObject.activeSelf) continue;   // ★ NEW
            bool on = i == rowIndex;   // ★ NEW
            RectTransform r = rows[i].root;   // ★ NEW
            float x = Mathf.Lerp(r.anchoredPosition.x, rowHome[i].x - (on ? selectedJut : 0f), follow);   // ★ NEW
            r.anchoredPosition = new Vector2(x, rowHome[i].y);   // ★ NEW
            r.localScale = Vector3.one * (on ? Mathf.Lerp(1f, selectedScale, u) + 0.06f * bump : 1f);   // ★ NEW
        }   // ★ NEW
    }   // ★ NEW

    void Toast(string text)   // ★ NEW
    {   // ★ NEW
        if (toast == null) return;   // ★ NEW
        toast.text = text;   // ★ NEW
        toastUntil = Time.unscaledTime + toastTime;   // ★ NEW
    }   // ★ NEW
}   // ★ NEW
