using System;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Prototype battle menu for the ability lab: a slanted command list plus a slanted move list.
// Turns go Shebu -> Milo -> Brutus -> Shebu ...; the turn passes when a move (or Milo's PASS) finishes.
// Brutus's turn is automatic (BrutusLab.TakeTurn); switch it off with brutusTakesTurns.
// Shebu: E attack, Q abilities, R Scent Sight (free, keeps the turn), T / Esc placeholders.
// Milo (teal): E attack, Q skills, R defend, F pass.
// W/S + Enter work too. Moves cost the party's Energy (shared, kept in AbilityLab); Shebu gets +1 at the start of his turn.
// Moves the party can't use right now are greyed out. F5 resets to Shebu's turn.
public class LabMenu : MonoBehaviour
{
    [Serializable]
    public class Command
    {
        public RectTransform root;  // the tilted row; slides left and pops like the ability rows when selected
        public Image plate;         // black, accent colour when selected
        public TMP_Text label;
        public TMP_Text subtitle;
        public TMP_Text key;        // letter in the badge
    }

    // Text for one command row
    [Serializable]
    public class CommandText
    {
        public string key;
        public string label;
        public string subtitle;

        public CommandText(string key, string label, string subtitle)
        {
            this.key = key;
            this.label = label;
            this.subtitle = subtitle;
        }
    }

    // Text for one move, shown on its row and on the tooltip
    [Serializable]
    public class MoveInfo
    {
        public string name;
        public string hint;   // one line
        public int cost;
        public string input;  // "TIMED: E", "MASH E", "ARROWS" ...

        public MoveInfo(string name, string hint, int cost, string input)
        {
            this.name = name;
            this.hint = hint;
            this.cost = cost;
            this.input = input;
        }
    }

    // One row of the move list
    [Serializable]
    public class AbilityRow
    {
        public RectTransform root;  // its x is pushed left when selected
        public Image plate;         // black, accent colour when selected
        public TMP_Text number;     // digit inside the cream circle
        public TMP_Text label;
        public Image[] pips;        // cost pips, shown up to the move's cost
    }

    public AbilityLab lab;
    public MiloLab milo;
    public BrutusLab brutus;
    public bool brutusTakesTurns = true;   // off = the party takes turns and Brutus only attacks on the dev keys

    [Header("Commands")]
    public GameObject commandCluster;  // hidden while the move list is open
    public Command attack;             // top to bottom: attack, abilities, sniff, item, run
    public Command abilities;
    public Command sniff;
    public Command item;
    public Command run;
    public TMP_Text commandHint;       // footer; its gold rich-text colour follows the acting dog

    [Header("Ability list")]
    public GameObject cardsPanel;      // root of the whole move menu
    public RectTransform slide;        // red band, header, rows and hint: slides in from the right
    public float slideOffset = 800f;
    public float slideTime = 0.2f;
    public AbilityRow[] rows;          // 8 rows; Milo uses the first 3
    public float rowSpacing = 60f;     // rows are laid out from these, centred on the list
    public float[] rowStagger = { 0f, 14f, -6f, 20f, -12f, 10f, -20f, 6f };
    public float selectedJut = 30f;    // selected row sticks out this far to the left
    public float selectedScale = 1.06f;
    public float popTime = 0.1f;       // scale pop when the selection changes
    public TMP_Text listTitle;         // ABILITIES / SKILLS
    public TMP_Text listHint;
    public Image[] energyPips;         // header pips: the party's Energy (AbilityLab.energy)
    public float inputDelay = 0.3f;    // menu ignores keys this long after a move ends (stops a late mashed E)

    [Header("Menu camera")]
    public CinemachineCamera mainCam;  // move camera
    public CinemachineCamera menuCam;  // low behind the acting dog's shoulder while the menu is up
    [Tooltip("Camera spot from the acting dog: right, up, back, measured along the dog's line to Brutus")]
    public Vector3 shoulderOffset = new Vector3(1.45f, 1f, -2.05f);
    public float lookHeight = -0.25f;  // aim point height at Brutus
    public float retargetTime = 0.4f;  // ease from one dog to the other on a turn change

    [Header("Turn")]
    public int acting;                 // 0 Shebu, 1 Milo
    public RectTransform turnTag;      // top left, "SHEBU'S TURN"
    public Image turnPlate;
    public TMP_Text turnLabel;
    public float turnPopTime = 0.25f;
    public CanvasGroup shebuTag;       // party tags, bottom left
    public CanvasGroup miloTag;
    [Range(0f, 1f)]
    public float dimAlpha = 0.55f;     // the dog that isn't acting
    public float actingTagScale = 1.08f;

    [Header("Tooltip")]
    public RectTransform tooltip;      // child of the list, so it shares the tilt
    public float tooltipGap = 6f;      // space between the tooltip and the selected row
    public float tooltipSlideTime = 0.1f;
    public TMP_Text tipNumber;         // inside the red burst
    public TMP_Text tipName;
    public TMP_Text tipHint;
    public TMP_Text tipEnergy;
    public TMP_Text tipInput;

    [Header("Moves")]
    public MoveInfo[] moves =
    {
        new MoveInfo("SONIC BARK", "Hold E, let go at the top: Off balance.", 2, "HOLD E"),
        new MoveInfo("IRON FUR", "Gold needle: block and reflect a hit.", 2, "TIMED: E"),
        new MoveInfo("AFTERIMAGE ZOOMIES", "Tap E each lap: copies take his hit.", 3, "TIMED: E"),
        new MoveInfo("JOY BURST", "E as the ring closes: Charmed.", 2, "TIMED: E"),
        new MoveInfo("CONTAGIOUS YAWN", "Brutus is Sleepy: slow wind-ups.", 1, "AUTO"),
        new MoveInfo("DUST STORM", "Mash E: Blinded, half his attacks miss.", 2, "MASH E"),
        new MoveInfo("SCENT SIGHT", "Hold E: his mood and next attack.", 0, "HOLD E"),
        new MoveInfo("MOON HOWL", "Finisher, Off balance only. E on the beat.", 0, "RHYTHM: E"),
    };

    [Header("Milo")]
    public CommandText[] miloCommands =
    {
        new CommandText("E", "ATTACK", "Quick bite"),
        new CommandText("Q", "SKILLS", "Snarl, block, wag"),
        new CommandText("R", "DEFEND", "Brace till next turn"),
        new CommandText("F", "PASS", "Give the turn back"),
    };
    public MoveInfo[] miloMoves =
    {
        new MoveInfo("SNARL", "E as the ring closes on Brutus.", 2, "TIMED: E"),
        new MoveInfo("BODY BLOCK", "Brutus must hit Milo: hit halved.", 1, "AUTO"),
        new MoveInfo("TAIL WAG", "Stop the needle in the gold.", 2, "TIMED: E"),
    };

    [Header("Toast")]
    public TMP_Text toast;
    public float toastTime = 1.4f;

    [Header("Look")]
    public Color gold = new Color32(0xFF, 0xB6, 0x27, 0xFF);
    public Color teal = new Color32(0x3F, 0xC1, 0xC9, 0xFF);
    public Color ink = new Color32(0x14, 0x11, 0x0F, 0xFF);
    public Color cream = new Color32(0xFF, 0xF4, 0xDC, 0xFF);
    public Color red = new Color32(0xE8, 0x43, 0x2E, 0xFF);

    static readonly Key[] digitKeys =
        { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8 };

    bool cardsOpen;
    int cardIndex;
    float toastUntil;
    float inputReadyAt;
    bool menuCamOn;
    bool turnPending;       // the acting dog used its turn; it passes once the move is done
    bool brutusTurn;        // Brutus is taking his turn; Shebu's comes when he's done
    int shownEnergy = -1;   // Energy the header pips show, so they only redraw on a change
    float slideT;          // 0 hidden, 1 fully in
    float popStart = -1f;
    Vector2[] rowHome;
    Vector2 tipFrom, tipTo;
    float tipStart = -1f;
    Command[] commands;     // in screen order
    Vector2[] commandHome;
    int commandIndex;
    int commandCount;
    float commandPopStart = -1f;
    CommandText[] shebuCommands; // read from the scene at Start
    string commandHintText, listHintText;
    float turnStart = -1f;
    Vector2 turnTagHome;
    Vector3 shebuSpot, miloSpot, brutusSpot;
    Vector3 camFromPos, camToPos;
    Quaternion camFromRot, camToRot;
    float camMoveStart = -1f;

    Color Accent => acting == 0 ? gold : teal;
    MoveInfo[] Moves => acting == 0 ? moves : miloMoves;
    bool Busy => lab.Busy || (milo != null && milo.Busy) || (brutus != null && brutus.Busy);

    void Start()
    {
        cardsOpen = false;
        commands = new[] { attack, abilities, sniff, item, run };
        commandHome = new Vector2[commands.Length];
        shebuCommands = new CommandText[commands.Length];
        for (int i = 0; i < commands.Length; i++)
        {
            Command c = commands[i];
            commandHome[i] = c.root.anchoredPosition;
            shebuCommands[i] = new CommandText(c.key != null ? c.key.text : "", c.label.text, c.subtitle.text);
        }
        commandHintText = commandHint != null ? commandHint.text : "";
        listHintText = listHint != null ? listHint.text : "";
        toast.text = "";

        shebuSpot = lab.shebu.position;
        miloSpot = milo != null ? milo.milo.position : shebuSpot;
        brutusSpot = lab.brutus.position;
        if (turnTag != null) turnTagHome = turnTag.anchoredPosition;

        slideT = 0f;
        cardsPanel.SetActive(false);
        SetTurn(acting, true);
        SetMenuCam(true);
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.f5Key.wasPressedThisFrame)
        {
            turnPending = brutusTurn = false;
            cardsOpen = false;
            SetTurn(0, true); // instant: no +1 Energy on a reset
        }

        // The menu hides while a move plays (including the F-key dev moves)
        bool busy = Busy;
        if (turnPending && !busy)
        {
            turnPending = false;
            NextTurn();
        }

        // Brutus is done: back to Shebu
        if (brutusTurn && !busy)
        {
            brutusTurn = false;
            SetTurn(0, false);
        }

        // Header pips follow the party's Energy (moves spend it, Moon Howl refills it)
        if (lab.energy != shownEnergy) RefreshEnergy();

        toast.alpha = Mathf.Clamp01((toastUntil - Time.unscaledTime) / 0.3f);
        AnimateTurnTag();
        AnimateMenuCam();

        // Move list slides in while open, out when closed or a move starts
        bool showCards = cardsOpen && !busy;
        slideT = Mathf.MoveTowards(slideT, showCards ? 1f : 0f, Time.unscaledDeltaTime / slideTime);
        commandCluster.SetActive(!busy && !turnPending && !brutusTurn && !cardsOpen && slideT <= 0f); // back once the list has slid away
        cardsPanel.SetActive(slideT > 0f);
        if (slideT > 0f) AnimateList();
        if (commandCluster.activeSelf) AnimateCommands();

        // Menu cam while choosing, the move cameras while a move plays
        if (!busy != menuCamOn) SetMenuCam(!busy);

        if (busy) inputReadyAt = Time.unscaledTime + inputDelay;
        if (busy || turnPending || brutusTurn || kb == null || Time.unscaledTime < inputReadyAt) return;

        if (cardsOpen) CardInput(kb);
        else CommandInput(kb);
    }

    // ---------------------------------------------------------------- turns

    // Shebu -> Milo -> Brutus -> Shebu. Without Milo or Brutus their turn is skipped.
    void NextTurn()
    {
        if (acting == 0 && milo != null) { SetTurn(1, false); return; }
        if (brutusTakesTurns && brutus != null && brutus.TakeTurn()) { brutusTurn = true; return; }
        SetTurn(0, false);
    }

    // Retheme the menu for the acting dog and swing the menu cam over to it
    void SetTurn(int member, bool instant)
    {
        if (milo == null) member = 0;
        acting = member;

        // Shebu's turn: the party gets 1 Energy back, and a heads-up when the finisher is open
        if (acting == 0 && !instant)
        {
            lab.energy = Mathf.Min(lab.energy + 1, lab.maxEnergy);
            if (lab.offBalance) Toast("BRUTUS IS OFF BALANCE: MOON HOWL!");
        }
        Color accent = Accent;
        string hex = "#" + ColorUtility.ToHtmlStringRGB(accent);

        // Command rows: Shebu has five, Milo four
        CommandText[] texts = acting == 0 ? shebuCommands : miloCommands;
        commandCount = Mathf.Min(texts.Length, commands.Length);
        for (int i = 0; i < commands.Length; i++)
        {
            bool shown = i < commandCount;
            commands[i].root.parent.gameObject.SetActive(shown); // the layout slot
            if (!shown) continue;
            commands[i].label.text = texts[i].label;
            commands[i].subtitle.text = texts[i].subtitle;
            if (commands[i].key != null) commands[i].key.text = texts[i].key;
        }
        if (commandHint != null) commandHint.text = commandHintText.Replace("#FFB627", hex);
        Highlight(0); // ATTACK

        // Move list
        MoveInfo[] list = Moves;
        int count = Mathf.Min(list.Length, rows.Length);
        rowHome = new Vector2[rows.Length];
        float top = (count - 1) * 0.5f * rowSpacing;
        for (int i = 0; i < rows.Length; i++)
        {
            bool shown = i < count;
            rows[i].root.gameObject.SetActive(shown);
            float x = i < rowStagger.Length ? rowStagger[i] : 0f;
            rowHome[i] = new Vector2(x, top - i * rowSpacing);
            rows[i].root.anchoredPosition = rowHome[i];
            if (!shown) continue;
            MoveInfo m = list[i];
            rows[i].number.text = (i + 1).ToString();
            rows[i].label.text = m.name;
            for (int p = 0; p < rows[i].pips.Length; p++) rows[i].pips[p].gameObject.SetActive(p < m.cost);
        }
        if (listTitle != null)
        {
            listTitle.text = acting == 0 ? "ABILITIES" : "SKILLS";
            listTitle.color = accent;
        }
        if (listHint != null) listHint.text = listHintText.Replace("#FFB627", hex).Replace("1-8", "1-" + count);
        tipEnergy.color = accent;
        RefreshEnergy();

        cardsOpen = false;
        cardIndex = 0;
        RefreshCards();
        tooltip.anchoredPosition = tipFrom = tipTo; // no slide on the first show

        // Turn tag and party tags
        if (turnLabel != null) turnLabel.text = (acting == 0 ? "SHEBU" : "MILO") + "'S TURN";
        if (turnPlate != null) turnPlate.color = accent;
        turnStart = instant ? -10f : Time.unscaledTime;
        SetPartyTag(shebuTag, acting == 0);
        SetPartyTag(miloTag, acting == 1);

        // Menu cam eases over to the new dog (or snaps there at Start)
        if (menuCam != null)
        {
            ShoulderPose(acting == 0 ? shebuSpot : miloSpot, out camToPos, out camToRot);
            if (instant) menuCam.transform.SetPositionAndRotation(camToPos, camToRot);
            camFromPos = menuCam.transform.position;
            camFromRot = menuCam.transform.rotation;
            camMoveStart = instant ? -10f : Time.unscaledTime;
        }

        if (acting == 1 && !instant) milo.OnTurnStart();
        inputReadyAt = Time.unscaledTime + inputDelay;
    }

    void SetPartyTag(CanvasGroup tag, bool on)
    {
        if (tag == null) return;
        tag.alpha = on ? 1f : dimAlpha;
        tag.transform.localScale = Vector3.one * (on ? actingTagScale : 1f);
    }

    // Behind the dog's shoulder, looking past it at Brutus
    void ShoulderPose(Vector3 dog, out Vector3 pos, out Quaternion rot)
    {
        Vector3 forward = brutusSpot - dog;
        forward.y = 0f;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        pos = dog + right * shoulderOffset.x + Vector3.up * shoulderOffset.y + forward * shoulderOffset.z;
        rot = Quaternion.LookRotation(brutusSpot + Vector3.up * lookHeight - pos);
    }

    void AnimateMenuCam()
    {
        if (menuCam == null || camMoveStart < 0f) return;
        float u = Mathf.Clamp01((Time.unscaledTime - camMoveStart) / retargetTime);
        float e = u * u * (3f - 2f * u); // ease in and out
        menuCam.transform.SetPositionAndRotation(Vector3.Lerp(camFromPos, camToPos, e), Quaternion.Slerp(camFromRot, camToRot, e));
        if (u >= 1f) camMoveStart = -1f;
    }

    // Turn tag slides in from the left with a little overshoot
    void AnimateTurnTag()
    {
        if (turnTag == null) return;
        float u = Mathf.Clamp01((Time.unscaledTime - turnStart) / turnPopTime);
        float back = 1f - u;
        float s = 1f + 0.15f * Mathf.Sin(u * Mathf.PI);
        turnTag.localScale = Vector3.one * s;
        turnTag.anchoredPosition = turnTagHome + new Vector2(-60f * back * back, 0f);
    }

    // ---------------------------------------------------------------- commands

    void CommandInput(Keyboard kb)
    {
        int count = commandCount;
        if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Highlight((commandIndex + count - 1) % count);
        else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Highlight((commandIndex + 1) % count);
        else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) UseCommand(commandIndex);
        else if (kb.eKey.wasPressedThisFrame) UseCommand(0);
        else if (kb.qKey.wasPressedThisFrame) UseCommand(1);
        else if (kb.rKey.wasPressedThisFrame) UseCommand(2);
        else if (acting == 0 && kb.tKey.wasPressedThisFrame) UseCommand(3);
        else if (acting == 0 && kb.escapeKey.wasPressedThisFrame) UseCommand(4);
        else if (acting == 1 && kb.fKey.wasPressedThisFrame) UseCommand(3);
    }

    // Shebu: 0 attack, 1 abilities, 2 sniff, 3 item, 4 run
    // Milo:  0 attack, 1 skills, 2 defend, 3 pass
    void UseCommand(int index)
    {
        Highlight(index);
        if (index == 1)
        {
            cardsOpen = true;
            cardIndex = 0;
            RefreshCards();
            return;
        }

        if (acting == 0)
        {
            switch (index)
            {
                case 0: lab.PlayAttack(); turnPending = true; break;
                case 2: lab.PlayAbility(6); break; // Scent Sight: free, and Shebu keeps his turn
                case 3: Placeholder("ITEM"); break;
                case 4: Placeholder("RUN"); break;
            }
        }
        else
        {
            switch (index)
            {
                case 0: milo.PlayAttack(); break;
                case 2: milo.PlayDefend(); break;
                case 3: Toast("MILO PASSES"); break;
            }
            turnPending = true;
        }
    }

    void Placeholder(string name)
    {
        Toast(name + ": not in the lab yet");
    }

    void Toast(string text)
    {
        toast.text = text;
        toastUntil = Time.unscaledTime + toastTime;
    }

    // Selected command: accent plate, ink text. The rest: ink plate, cream text
    void Highlight(int index)
    {
        commandIndex = index;
        Color accent = Accent;
        for (int i = 0; i < commands.Length; i++)
        {
            bool on = i == index;
            Command cmd = commands[i];
            cmd.plate.color = on ? accent : ink;
            cmd.label.color = on ? ink : cream;
            Color sub = on ? ink : cream;
            sub.a = 0.75f;
            cmd.subtitle.color = sub;
        }
        commandPopStart = Time.unscaledTime;
    }

    // Same jut and pop as the ability rows
    void AnimateCommands()
    {
        float u = Mathf.Clamp01((Time.unscaledTime - commandPopStart) / popTime);
        float bump = Mathf.Sin(u * Mathf.PI);
        float follow = 1f - Mathf.Exp(-30f * Time.unscaledDeltaTime);
        for (int i = 0; i < commandCount; i++)
        {
            bool on = i == commandIndex;
            RectTransform r = commands[i].root;
            float x = Mathf.Lerp(r.anchoredPosition.x, commandHome[i].x - (on ? selectedJut : 0f), follow);
            r.anchoredPosition = new Vector2(x, commandHome[i].y);
            r.localScale = Vector3.one * (on ? Mathf.Lerp(1f, selectedScale, u) + 0.06f * bump : 1f);
        }
    }

    // Menu cam goes just above the main cam, or just below it; the brain blends
    void SetMenuCam(bool on)
    {
        menuCamOn = on;
        if (mainCam == null || menuCam == null) return;
        int basePriority = mainCam.Priority.Enabled ? mainCam.Priority.Value : 0;
        menuCam.Priority = basePriority + (on ? 1 : -1);
    }

    // ---------------------------------------------------------------- move list

    void CardInput(Keyboard kb)
    {
        int count = Mathf.Min(Moves.Length, rows.Length);
        if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
        {
            cardIndex = (cardIndex + count - 1) % count;
            RefreshCards();
        }
        else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
        {
            cardIndex = (cardIndex + 1) % count;
            RefreshCards();
        }
        else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Pick(cardIndex);
        else if (kb.qKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)
        {
            cardsOpen = false; // back to the commands
        }
        else
        {
            // Digits pick a move directly
            for (int i = 0; i < count && i < digitKeys.Length; i++)
                if (kb[digitKeys[i]].wasPressedThisFrame) { Pick(i); break; }
        }
    }

    // Close the menu, pay the Energy and play the move; the turn passes when it's done
    void Pick(int index)
    {
        cardIndex = index;
        RefreshCards();

        // Greyed-out moves only say why
        string why = WhyNot(index);
        if (why != null)
        {
            Toast(why);
            return;
        }

        cardsOpen = false;
        lab.energy -= Moves[index].cost;
        if (acting == 0) lab.PlayAbility(index);
        else milo.PlaySkill(index);
        bool freeLook = acting == 0 && index == 6; // Scent Sight keeps the turn
        if (!freeLook) turnPending = true;
    }

    // Why a move can't be used right now, or null if it can
    string WhyNot(int index)
    {
        if (Moves[index].cost > lab.energy) return "NOT ENOUGH ENERGY";
        if (acting == 0 && index == 7 && !lab.offBalance) return "MOON HOWL: knock Brutus Off balance first";
        return null;
    }

    // Header pips: one lit per point of the party's Energy
    void RefreshEnergy()
    {
        shownEnergy = lab.energy;
        Color accent = Accent;
        for (int i = 0; i < energyPips.Length; i++)
            energyPips[i].color = i < lab.energy ? accent : new Color(cream.r, cream.g, cream.b, 0.25f);
        if (cardsPanel.activeSelf) RefreshCards(); // greyed rows may have changed
    }

    // Slide, selected row jut and the selection pop
    void AnimateList()
    {
        float e = slideT * slideT * (3f - 2f * slideT);
        slide.anchoredPosition = new Vector2((1f - e) * slideOffset, 0f);
        float u = Mathf.Clamp01((Time.unscaledTime - popStart) / popTime);
        float bump = Mathf.Sin(u * Mathf.PI);

        // Tooltip slides to the selected row, easing out
        float k = Mathf.Clamp01((Time.unscaledTime - tipStart) / tooltipSlideTime);
        tooltip.anchoredPosition = Vector2.Lerp(tipFrom, tipTo, 1f - (1f - k) * (1f - k));

        float follow = 1f - Mathf.Exp(-30f * Time.unscaledDeltaTime);
        for (int i = 0; i < rows.Length; i++)
        {
            if (!rows[i].root.gameObject.activeSelf) continue;
            bool on = i == cardIndex;
            RectTransform r = rows[i].root;
            float x = Mathf.Lerp(r.anchoredPosition.x, rowHome[i].x - (on ? selectedJut : 0f), follow);
            r.anchoredPosition = new Vector2(x, rowHome[i].y);
            r.localScale = Vector3.one * (on ? Mathf.Lerp(1f, selectedScale, u) + 0.06f * bump : 1f);
        }
    }

    // Accent plate and black text on the selected row; the tooltip shows that move next to it
    void RefreshCards()
    {
        Color accent = Accent;
        int count = Mathf.Min(Moves.Length, rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            // Moves that can't be used right now are dimmed
            bool on = i == cardIndex;
            bool usable = i >= count || WhyNot(i) == null;
            rows[i].plate.color = on ? accent : ink;
            Color text = on ? ink : cream;
            if (!usable) text.a = 0.4f;
            rows[i].label.color = text;
            foreach (Image pip in rows[i].pips) pip.color = on ? ink : accent;
        }
        rows[cardIndex].root.SetAsLastSibling(); // drawn over its neighbours
        tooltip.SetAsLastSibling();

        MoveInfo m = Moves[cardIndex];
        tipNumber.text = (cardIndex + 1).ToString();
        tipName.text = m.name;
        tipHint.text = m.hint;
        tipEnergy.text = m.cost == 0 ? "FREE" : m.cost > lab.energy ? "NEED " + m.cost + " ENERGY" : m.cost + " ENERGY";
        tipInput.text = m.input;
        popStart = Time.unscaledTime;

        // Right edge of the tooltip sits tooltipGap left of the selected (jutted) row
        Vector2 home = rowHome[cardIndex];
        float x = home.x - selectedJut - rows[cardIndex].root.rect.width * 0.5f * selectedScale - tooltipGap - tooltip.rect.width * 0.5f;
        tipFrom = tooltip.anchoredPosition;
        tipTo = new Vector2(x, home.y);
        tipStart = Time.unscaledTime;
    }
}
