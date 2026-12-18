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
// Shebu's menu shows only the moves listed in shebuMenuMoves (indices into 'moves' / AbilityLab), in that order;
// the rest stay playable on their dev keys. The list scrolls when there are more moves than rows;
// digits 1-9 (0 = 10) pick a row by its number.
// Every move has a kind (Loud / Firm / Gentle / Ultimate), shown on the tooltip.
// Moves the party can't use right now are greyed out. F5 resets to Shebu's turn.
// Body Set (test moves): G opens each dog's BODY SET page (8 moves); Tab flips between it and the ABILITIES / SKILLS page.
// Pip (lilac) acts after Milo: E nip, G body set, F pass.
// Party keys: Shift+1 Shebu solo, Shift+2 Shebu + Milo, Shift+3 Shebu + Pip, Shift+4 all three. Shift+5 refills Energy.
// B opens the BRUTUS picker: force one of his 8 Body Set attacks (no Energy, the turn stays).
// L opens the DOG LANGUAGE page (any dog's turn): Shebu's Turn Away / Shake Off / Play Bow, Milo's Curve Walk,
// Pip's Offer Pandesal (each hands the turn straight to Brutus), and Brutus's Chest Puff (lines it up as his next attack).
// M cycles Brutus's mood (Proud / Angry / Scared), so each move can be tried against each mood.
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
        public LabKind kind;

        public MoveInfo(string name, string hint, int cost, string input, LabKind kind)
        {
            this.name = name;
            this.hint = hint;
            this.cost = cost;
            this.input = input;
            this.kind = kind;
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
    public PipLab pip;
    public BrutusLab brutus;
    public bool brutusTakesTurns = true;   // off = the party takes turns and Brutus only attacks on the dev keys

    // ★ NEW Clip test: the menu only offers the moves that play the rebuilt DEV attack clips
    // (DEV_Shebu_Milo_Attacks.fbx, DEV_Brutus_Attacks.fbx). Untick to get the full lab menu back; no move is deleted.
    [Header("Clip test (untick for the full lab menu)")]
    public bool clipTest = true;
    // E ATTACK is the normal attack (one button); Q ABILITIES lists each clip move on its own
    public CommandText[] clipShebuCommands =
    {
        new CommandText("E", "ATTACK", "Normal attack: the combo"),
        new CommandText("Q", "ABILITIES", "Bite, Tail Bite, Pounce"),
        new CommandText("B", "BRUTUS", "Pick his clip attack"),
        new CommandText("F", "PASS", "Give the turn on"),
    };
    public CommandText[] clipMiloCommands =
    {
        new CommandText("E", "ATTACK", "Normal attack: Check + Headbutt"),
        new CommandText("Q", "ABILITIES", "Shoulder Check, Headbutt"),
        new CommandText("B", "BRUTUS", "Pick his clip attack"),
        new CommandText("F", "PASS", "Give the turn on"),
    };
    public CommandText[] clipPipCommands =
    {
        new CommandText("E", "ATTACK", "Normal attack: puppy nip"),
        new CommandText("B", "BRUTUS", "Pick his clip attack"),
        new CommandText("F", "PASS", "Give the turn on"),
    };
    // ★ NEW Q opens these lists: each clip move is its own ability (free, so they can be tried over and over)
    public MoveInfo[] clipShebuMoves =
    {
        new MoveInfo("BITE", "Dash in and bite (Bite clip).", 0, "PICK", LabKind.Firm),
        new MoveInfo("TAIL BITE", "Spin and bite (TailBite clip).", 0, "PICK", LabKind.Firm),
        new MoveInfo("POUNCE", "Leap on him, then E on the bounce for a 2nd hit.", 0, "TIMED: E", LabKind.Loud),
    };
    public MoveInfo[] clipMiloMoves =
    {
        new MoveInfo("SHOULDER CHECK", "Slow dash, heavy shoulder (ShoulderCheck clip).", 0, "PICK", LabKind.Firm),
        new MoveInfo("HEADBUTT", "Dash in and headbutt: big stagger (Headbutt clip).", 0, "PICK", LabKind.Firm),
    };
    public MoveInfo[] clipPipMoves =
    {
        new MoveInfo("NIP", "Puppy nip (Shebu's Bite clip, pup size).", 0, "PICK", LabKind.Firm),
    };
    public int[] brutusClipAttacks = { 5, 6, 4, 7, 8 };   // BrutusLab.Attack: Crushing Pounce, Scruff Shake, Ground Stomp, Brick Wall, Stampede
    public MoveInfo[] brutusClipPicks =
    {
        new MoveInfo("CRUSHING POUNCE", "Pounce clip. Dodge / parry the landing, SPACE over the ring.", 0, "SPACE / F, SPACE", LabKind.Loud),
        new MoveInfo("SCRUFF SHAKE", "ScruffShake clip. Dodge / parry; caught = mash A/D.", 0, "SPACE / F, MASH A/D", LabKind.Firm),
        new MoveInfo("GROUND STOMP", "RearUp clip. SPACE to hop the ring.", 0, "SPACE", LabKind.Loud),
        new MoveInfo("BRICK WALL", "BrickWall clip. No hit: Loud / Firm moves bounce back.", 0, "NONE", LabKind.Firm),
        new MoveInfo("STAMPEDE", "Charge clip x3. Rage only (Shift+F12).", 0, "SPACE / F x3", LabKind.Loud),
    };

    // ★ NEW Battle Loop (P): the party's commands and MOVES lists while the loop is on (AbilityLab.Loop.cs plays them).
    // Moves cost the party's Energy here too (max 6 in the loop); normal attacks are free and give Energy back. Team moves hide when a dog they need is out of the party.   // ★ CHANGED
    static readonly CommandText[] loopShebuCommands =   // ★ NEW
    {
        new CommandText("Q", "MOVES", "Bite, Pounce, Play Bow, Sandwich"),
        new CommandText("R", "SNIFF", "Free: his mood only"),
        new CommandText("H", "HOLD-UP", "When he's Off balance"),
        new CommandText("F", "PASS", "Give the turn on"),
    };
    static readonly CommandText[] loopMiloCommands =   // ★ NEW
    {
        new CommandText("Q", "MOVES", "Headbutt, Check, Body Block, Sandwich"),
        new CommandText("H", "HOLD-UP", "When he's Off balance"),
        new CommandText("F", "PASS", "Give the turn on"),
    };
    static readonly CommandText[] loopPipCommands =   // ★ NEW
    {
        new CommandText("Q", "MOVES", "Nip, Offer Pandesal, Leg Dash"),
        new CommandText("R", "SNIFF", "Free: mood + favorite"),
        new CommandText("H", "HOLD-UP", "When he's Off balance"),
        new CommandText("F", "PASS", "Give the turn on"),
    };
    static readonly string[][] loopMoveIds =   // ★ NEW per dog, top to bottom (AbilityLab.PlayLoopMove ids)
    {
        new[] { "bite", "pounce", "bow", "sandwich" },
        new[] { "headbutt", "check", "block", "sandwich" },
        new[] { "nip", "offer", "dash" },
    };
    static readonly string[] finisherHints =   // ★ NEW
    {
        "Shebu alone: one huge pounce. Ends it: BEATEN BACK.",
        "Shebu + Milo bark as one. Ends it: BEATEN BACK.",
        "Pip peeks out under him, Shebu grabs. BEATEN BACK.",
        "All three pile on. Ends it: BEATEN BACK.",
    };
    const string loopHintText = "<color=#FFB627>Q</color> MOVES  ·  <color=#FFB627>R</color> SNIFF  ·  <color=#FFB627>F</color> PASS  ·  <color=#FFB627>E</color> ON THE RING  ·  <color=#FFB627>H / 5</color> HOLD-UP  ·  <color=#FFB627>SHIFT+1-4</color> PARTY  ·  <color=#FFB627>K</color> SPIRIT";   // ★ CHANGED K spirit layer; P is gone
    string[] loopIds = new string[0];          // ★ NEW the MOVES rows: ids
    MoveInfo[] loopInfos = new MoveInfo[0];    // ★ NEW the MOVES rows: text and Energy cost   // ★ CHANGED
    MoveInfo[] holdUpInfos = new MoveInfo[0];  // ★ NEW page 4: FINISHER, TALK
    MoveInfo[] talkInfos = new MoveInfo[0];    // ★ NEW page 5: the three things he might like
    bool reopenHoldUp;      // ★ NEW a move that keeps the turn: the hold-up comes back after it if he's still down
    bool holdUpGiven;       // ★ NEW the hold-up has been offered for this Off balance (so a solo party gets it before Brutus's turn)
    bool Loop => lab != null && (lab.loopOn || lab.battleLoopOnly);   // ★ CHANGED on from the first frame, whichever Start runs first

    [Header("Commands")]
    public GameObject commandCluster;  // hidden while the move list is open
    public Command attack;             // top to bottom: attack, abilities, sniff, item, run
    public Command abilities;
    public Command sniff;
    public Command item;
    public Command run;
    public Command extra;              // a sixth row: Shebu's BODY SET sits next to his abilities
    public TMP_Text commandHint;       // footer; its gold rich-text colour follows the acting dog

    [Header("Ability list")]
    public GameObject cardsPanel;      // root of the whole move menu
    public RectTransform slide;        // red band, header, rows and hint: slides in from the right
    public float slideOffset = 800f;
    public float slideTime = 0.2f;
    public AbilityRow[] rows;          // 8 rows; Milo uses the first 3, a longer list scrolls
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
    public int acting;                 // 0 Shebu, 1 Milo, 2 Pip
    [Range(1, 4)]
    public int partyMode = 4;          // 1 solo, 2 Shebu + Milo, 3 Shebu + Pip, 4 all three (Shift+1-4)
    public RectTransform turnTag;      // top left, "SHEBU'S TURN"
    public Image turnPlate;
    public TMP_Text turnLabel;
    public float turnPopTime = 0.25f;
    public CanvasGroup shebuTag;       // party tags, bottom left
    public CanvasGroup miloTag;
    public CanvasGroup pipTag;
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
    public TMP_Text tipKind;           // optional: without it the kind goes in front of the input
    public Color loudColor = new Color32(0xE8, 0x43, 0x2E, 0xFF);
    public Color firmColor = new Color32(0x8A, 0x5A, 0x3C, 0xFF);
    public Color gentleColor = new Color32(0xE8, 0x6F, 0xA8, 0xFF);
    public Color specialColor = new Color32(0x4D, 0xD9, 0xF2, 0xFF);

    [Header("Moves")]
    public MoveInfo[] moves =
    {
        new MoveInfo("SONIC BARK", "Hold E, let go at the top: Off balance.", 2, "HOLD E", LabKind.Loud),
        new MoveInfo("IRON FUR", "Gold needle: block and reflect a hit.", 2, "TIMED: E", LabKind.Firm),
        new MoveInfo("AFTERIMAGE ZOOMIES", "Tap E each lap: copies take his hit.", 3, "TIMED: E", LabKind.Loud),
        new MoveInfo("JOY BURST", "E as the ring closes: Charmed.", 2, "TIMED: E", LabKind.Gentle),
        new MoveInfo("CONTAGIOUS YAWN", "Brutus is Sleepy: slow wind-ups.", 1, "AUTO", LabKind.Gentle),
        new MoveInfo("DUST STORM", "Mash E: Blinded, half his attacks miss.", 2, "MASH E", LabKind.Firm),
        new MoveInfo("SCENT SIGHT", "Hold E: his mood and next attack.", 0, "HOLD E", LabKind.Gentle),
        new MoveInfo("MOON HOWL", "Finisher, Off balance only. E on the beat.", 0, "RHYTHM: E", LabKind.Ultimate),
        new MoveInfo("PUSANG GALA TRIP", "E as the stray cat reaches him: trip + tackle.", 2, "TIMED: E", LabKind.Loud),
        new MoveInfo("PUDDLE PORTAL", "Pick his puddle: uppercut headbutt, Dizzy.", 2, "ARROWS + E", LabKind.Firm),
        new MoveInfo("TILE DRIFT", "Hold A/D, tap the other in the gold: Sleepy.", 1, "HOLD A/D + TAP", LabKind.Gentle),
        new MoveInfo("WELCOME HOME RUSH", "Five passes, E on each. All five: RESPECT.", 4, "RHYTHM: E", LabKind.Ultimate),
    };

    // The list of moves shown in Shebu's menu, top to bottom: indices into 'moves' (and AbilityLab.PlayAbility).
    // Moves left out stay in 'moves' and keep their dev keys.
    public int[] shebuMenuMoves = { 8, 9, 10, 11 };   // Pusang Gala Trip, Puddle Portal, Tile Drift, Welcome Home Rush

    [Header("Milo")]
    public CommandText[] miloCommands =
    {
        new CommandText("E", "ATTACK", "Check + headbutt"),
        new CommandText("Q", "SKILLS", "Snarl, block, wag"),
        new CommandText("R", "DEFEND", "Brace till next turn"),
        new CommandText("F", "PASS", "Give the turn back"),
    };
    public MoveInfo[] miloMoves =
    {
        new MoveInfo("SNARL", "E as the ring closes on Brutus.", 2, "TIMED: E", LabKind.Loud),
        new MoveInfo("BODY BLOCK", "Brutus must hit Milo: hit halved.", 1, "AUTO", LabKind.Firm),
        new MoveInfo("TAIL WAG", "Stop the needle in the gold.", 2, "TIMED: E", LabKind.Gentle),
    };

    [Header("Pip")]
    public CommandText[] pipCommands =
    {
        new CommandText("E", "ATTACK", "Puppy nip"),
        new CommandText("G", "BODY SET", "8 test moves"),
        new CommandText("F", "PASS", "Give the turn back"),
    };

    [Header("Body Set (G, or Tab in the list)")]
    public MoveInfo[] shebuBody =
    {
        new MoveInfo("TENGA RADAR", "Hold E to scan, E to headbutt: free Sniff, weak spot.", 2, "HOLD E + TIMED E", LabKind.Special),
        new MoveInfo("BUNTOT PROPELLER", "Mash E to hover, E to drop on him: stagger.", 2, "MASH E + TIMED E", LabKind.Loud),
        new MoveInfo("PUWET BOMBA", "Hold E to wiggle, let go to bump: he laughs.", 1, "HOLD E", LabKind.Gentle),
        new MoveInfo("DIBDIB BUNGGO", "E on contact: stagger, Shebu guarded.", 2, "TIMED: E", LabKind.Firm),
        new MoveInfo("TAPAK LINDOL", "Hold E, let go at the top: Off balance.", 2, "HOLD E", LabKind.Firm),
        new MoveInfo("HAGIS LARUAN", "E at the top, A/D steer the comet: stagger.", 2, "TIMED E + A/D", LabKind.Loud),
        new MoveInfo("TALON LAMPAS", "Hold E to leap, E on landing: he turns round.", 2, "HOLD E + TIMED E", LabKind.Firm),
        new MoveInfo("SANDAL GRAVITY", "Hold E, let go BEFORE full: big Hostility drop.", 3, "HOLD E", LabKind.Gentle),
    };
    public MoveInfo[] miloBody =
    {
        new MoveInfo("NGISI SINDAK", "Hold E, let go at the biggest face: Scared.", 2, "HOLD E", LabKind.Loud),
        new MoveInfo("KALYE SLIDE", "Hold E to run, let go in the green: Off balance.", 2, "HOLD E", LabKind.Firm),
        new MoveInfo("BAKAL NA ULO", "Timed E: KLANG, big stagger, Milo guarded.", 2, "TIMED: E", LabKind.Firm),
        new MoveInfo("BALIKAT KIDLAT", "Hold E, let go on the flash: stagger.", 2, "HOLD E", LabKind.Loud),
        new MoveInfo("IKOT BANTAY", "WASD round the party, E: dome blocks a hit.", 3, "WASD + E", LabKind.Firm),
        new MoveInfo("KALMOT TATLO", "Three claws, E on each ring: stagger.", 2, "TIMED: E x3", LabKind.Loud),
        new MoveInfo("PATAY-PATAYAN", "Play dead, E after his '!': he stumbles.", 2, "TIMED: E", LabKind.Special),
        new MoveInfo("KUYA KALASAG", "Dome over the pup: hold F through his attack.", 2, "HOLD F (HIS TURN)", LabKind.Gentle),
    };
    public MoveInfo[] pipBody =
    {
        new MoveInfo("TALI TALI", "WASD round him, E to pull the yarn: Off balance.", 2, "WASD + E", LabKind.Firm),
        new MoveInfo("IYAK SIRENA", "Hold E, let go on the loudest wave: Angry to Scared.", 1, "HOLD E", LabKind.Loud),
        new MoveInfo("TUTA TALBOG", "Three head bounces, E on each landing.", 2, "TIMED: E x3", LabKind.Loud),
        new MoveInfo("SILIP-KILITI", "Mash E: tickle, he rolls over laughing.", 2, "MASH E", LabKind.Gentle),
        new MoveInfo("PANAGINIP BUBBLE", "A/D steer, E to pop over his head: Drowsy.", 2, "A/D + E", LabKind.Gentle),
        new MoveInfo("NAKAW TAG", "E to grab his tag, A/D to dodge: he wastes a turn.", 2, "TIMED E + A/D", LabKind.Firm),
        new MoveInfo("PAKPAK TAINGA", "Mash E to fly, E to drop the pandesal: Dizzy.", 2, "MASH E + TIMED E", LabKind.Firm),
        new MoveInfo("YIP SIGNAL", "E on the yip: next Shebu or Milo hit x2.", 1, "TIMED: E", LabKind.Special),
    };

    [Header("Brutus picker (B): forces one of his Body Set attacks")]
    public MoveInfo[] brutusPicks =
    {
        new MoveInfo("HUKAY TIRA", "Digs, '!', flings gravel. SPACE to jump.", 0, "SPACE", LabKind.Loud),
        new MoveInfo("BAKOD BAGSAK", "Rage. Slams the fence onto the party. SPACE to back away.", 0, "SPACE", LabKind.Firm),
        new MoveInfo("HABOL IKOT", "Stalks, late '!', lunge. F, tight; perfect = stagger.", 0, "F", LabKind.Firm),
        new MoveInfo("TAHOL BOMBA", "Chest puff: Q gentle wag cancels, or F on the bark.", 0, "Q / F", LabKind.Loud),
        new MoveInfo("HIGA HULOG", "Lies down... don't press E. Wait for '!', then F.", 0, "WAIT + F", LabKind.Firm),
        new MoveInfo("HILA TALI", "Grabs the collar. Mash E; each tug costs Energy.", 0, "MASH E", LabKind.Firm),
        new MoveInfo("UPO BIGAT", "Rage. Jumps; a shadow grows. SPACE out of it.", 0, "SPACE", LabKind.Firm),
        new MoveInfo("UGONG TAPAK", "Three stomps, three waves. SPACE on each.", 0, "SPACE x3", LabKind.Loud),
    };

    [Header("Dog Language (L): mood-reading moves. M cycles Brutus's mood")]
    public MoveInfo[] dogLanguage =
    {
        new MoveInfo("SHEBU: TURN AWAY", "Tap E: look away and sit. Slower wind-up. Best vs Proud.", 1, "TAP E", LabKind.Gentle),
        new MoveInfo("SHEBU: SHAKE OFF", "E on the '!': clear statuses, +Courage. Best vs Angry.", 1, "TIMED: E", LabKind.Gentle),
        new MoveInfo("SHEBU: PLAY BOW", "Hold E 1 s: cancels his next attack. Risky. Best vs Angry.", 2, "HOLD E", LabKind.Gentle),
        new MoveInfo("MILO: CURVE WALK", "Tap R: arc to Shebu's side and sit. Takes the hit.", 1, "TAP R", LabKind.Special),
        new MoveInfo("PIP: OFFER PANDESAL", "Tap Q: big drop if it's his favorite. Best vs Scared.", 1, "TAP Q", LabKind.Gentle),
        new MoveInfo("BRUTUS: CHEST PUFF", "Proud tell, next attack. Turn Away first = slow; Loud = fast.", 0, "SPACE / F", LabKind.Loud),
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

    // Digit n picks move n; 0 picks move 10
    static readonly Key[] digitKeys =
        { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0 };

    bool cardsOpen;
    int page;               // 0 abilities / skills, 1 body set, 2 the Brutus picker
    int cardIndex;          // the selected move
    int listTop;            // the move shown on the first row (the list scrolls)
    int visibleRows;        // rows in use: the moves, up to the number of rows
    float toastUntil;
    float inputReadyAt;
    bool menuCamOn;
    bool turnPending;       // the acting dog used its turn; it passes once the move is done
    bool brutusTurn;        // Brutus is taking his turn; Shebu's comes when he's done
    bool toBrutus;          // a Dog Language move was played: Brutus answers straight after it
    int shownEnergy = -1;   // Energy the header pips show, so they only redraw on a change
    int shownMax = -1;      // ★ NEW the max they were drawn for (5, or 6 in the Battle Loop)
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
    CommandText[] shebuCommands; // read from the scene at Start, plus BODY SET
    string commandHintText, listHintText;
    float turnStart = -1f;
    Vector2 turnTagHome;
    Vector3 shebuSpot, miloSpot, pipSpot, brutusSpot;
    Vector3 camFromPos, camToPos;
    Quaternion camFromRot, camToRot;
    float camMoveStart = -1f;

    Color Accent => acting == 0 ? gold : acting == 1 ? teal : pip.color;
    bool MiloIn => milo != null && lab.miloIn;
    bool PipIn => pip != null && lab.pipIn;

    // The list on the current page: the move each row plays, and its text.
    // Page 0: Shebu's abilities (shebuMenuMoves into 'moves') or Milo's skills. Page 1: the acting dog's Body Set.
    // Page 2: the Brutus picker.
    MoveInfo[] PageMoves => Loop ? (page == 4 ? holdUpInfos : page == 5 ? talkInfos : loopInfos)   // ★ NEW Battle Loop pages: 0 MOVES, 4 HOLD-UP, 5 TALK
        : page == 0 && clipTest ?(acting == 0 ? clipShebuMoves : acting == 1 ? clipMiloMoves : clipPipMoves)   // ★ NEW
        : page == 3 ? dogLanguage : page == 2 ? (clipTest ? brutusClipPicks : brutusPicks) : page == 1 ? (acting == 0 ? shebuBody : acting == 1 ? miloBody : pipBody)
        : acting == 0 ? moves : miloMoves;
    int MenuCount => page == 0 && acting == 0 && !clipTest && !Loop ? shebuMenuMoves.Length : PageMoves.Length;   // ★ CHANGED !Loop
    int MoveAt(int row) => page == 0 && acting == 0 && !clipTest && !Loop ? shebuMenuMoves[row] : row;   // ★ CHANGED !Loop
    MoveInfo InfoAt(int row) => PageMoves[MoveAt(row)];
    bool Busy => lab.Busy || (milo != null && milo.Busy) || (pip != null && pip.Busy) || (brutus != null && brutus.Busy);

    void Start()
    {
        cardsOpen = false;
        commands = extra != null && extra.root != null ? new[] { attack, abilities, sniff, item, run, extra } : new[] { attack, abilities, sniff, item, run };
        commandHome = new Vector2[commands.Length];
        for (int i = 0; i < commands.Length; i++) commandHome[i] = commands[i].root.anchoredPosition;

        // Shebu's rows come from the scene (E attack, Q abilities, R sniff, T item, Esc run), with BODY SET after abilities
        string[] shebuKeys = { "E", "Q", "R", "T", "ESC" };
        var list = new System.Collections.Generic.List<CommandText>();
        Command[] sceneRows = { attack, abilities, sniff, item, run };
        for (int i = 0; i < sceneRows.Length; i++) list.Add(new CommandText(shebuKeys[i], sceneRows[i].label.text, sceneRows[i].subtitle.text));
        list.Insert(2, new CommandText("G", "BODY SET", "8 test moves"));
        shebuCommands = list.ToArray();

        // Milo's rows are saved in the scene: add his BODY SET after SKILLS if it isn't there
        if (Array.FindIndex(miloCommands, c => c.key == "G") < 0)
        {
            var milos = new System.Collections.Generic.List<CommandText>(miloCommands);
            milos.Insert(Mathf.Min(2, milos.Count), new CommandText("G", "BODY SET", "8 test moves"));
            miloCommands = milos.ToArray();
        }
        commandHintText = (commandHint != null ? commandHint.text : "") + "  ·  <color=#FFB627>L</color> DOG LANGUAGE  ·  <color=#FFB627>M</color> MOOD";
        if (clipTest)   // ★ NEW only the clip moves: the scene's footer lists keys that are hidden now
        {
            commandHintText = "<color=#FFB627>E</color> ATTACK  ·  <color=#FFB627>Q</color> ABILITIES  ·  <color=#FFB627>B</color> BRUTUS  ·  <color=#FFB627>F</color> PASS  ·  <color=#FFB627>SHIFT+1-4</color> PARTY";
            if (brutus != null) brutus.turnPool = brutusClipAttacks;   // ★ NEW his own turn uses the clip attacks too
        }
        listHintText = listHint != null ? listHint.text : "";
        toast.text = "";

        shebuSpot = lab.shebu.position;
        miloSpot = milo != null ? milo.milo.position : shebuSpot;
        pipSpot = pip != null ? pip.pip.position : shebuSpot;
        brutusSpot = lab.brutus.position;
        if (turnTag != null) turnTagHome = turnTag.anchoredPosition;

        slideT = 0f;
        cardsPanel.SetActive(false);
        SetParty(partyMode, false);
        SetTurn(acting, true);
        SetMenuCam(true);
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.f5Key.wasPressedThisFrame && !Loop)   // ★ CHANGED no F5 restart in the Battle Loop
        {
            turnPending = brutusTurn = toBrutus = false;
            reopenHoldUp = holdUpGiven = false;   // ★ NEW
            cardsOpen = false;
            SetTurn(0, true); // instant: no +1 Energy on a reset
        }
        // ★ CHANGED the P toggle is gone: the Battle Loop is the lab's only fight (AbilityLab.battleLoopOnly)

        // ★ NEW K (in the loop): the finishers' spirit layer on / off
        if (kb != null && Loop && kb.kKey.wasPressedThisFrame && !Busy)
        {
            lab.spiritLayer = !lab.spiritLayer;
            Toast("SPIRIT LAYER: " + (lab.spiritLayer ? "ON" : "OFF"));
        }

        // The menu hides while a move plays (including the F-key dev moves)
        bool busy = Busy;

        // Party keys (Shift+1-4) and an Energy refill (Shift+5), between moves
        if (kb != null && !busy && !turnPending && !brutusTurn && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed))
        {
            if (kb.digit1Key.wasPressedThisFrame) SetParty(1, true);
            else if (kb.digit2Key.wasPressedThisFrame) SetParty(2, true);
            else if (kb.digit3Key.wasPressedThisFrame) SetParty(3, true);
            else if (kb.digit4Key.wasPressedThisFrame) SetParty(4, true);
            else if (kb.digit5Key.wasPressedThisFrame)
            {
                lab.energy = lab.maxEnergy;
                Toast("DEV: ENERGY FULL");
            }
        }
        if (Loop && !lab.offBalance) holdUpGiven = false;   // ★ NEW
        if (turnPending && !busy)
        {
            turnPending = false;
            // ★ NEW Battle Loop: the move that knocked him Off balance opens the hold-up for the same dog first
            if (Loop && lab.offBalance && !lab.loopOver && !holdUpGiven)
            {
                holdUpGiven = true;
                OpenHoldUp();
            }
            else NextTurn();   // ★ CHANGED (now the else)
        }

        // Brutus is done: back to Shebu
        if (brutusTurn && !busy)
        {
            brutusTurn = false;
            SetTurn(0, false);
        }

        // ★ NEW a talk or a sniff kept the turn: the hold-up comes back while he's still down
        if (reopenHoldUp && !busy)
        {
            reopenHoldUp = false;
            if (Loop && lab.offBalance && !lab.loopOver) OpenHoldUp();
        }

        // Header pips follow the party's Energy (moves spend it, Moon Howl refills it) (the Battle Loop too)   // ★ CHANGED
        if (PipValue != shownEnergy || lab.maxEnergy != shownMax) RefreshEnergy();   // ★ CHANGED the loop changes the max too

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

        // ★ NEW Battle Loop over (BEATEN BACK or RESPECT): no more commands until F5 or P
        if (Loop && lab.loopOver)
        {
            cardsOpen = false;
            if (kb.eKey.wasPressedThisFrame || kb.qKey.wasPressedThisFrame || kb.rKey.wasPressedThisFrame || kb.hKey.wasPressedThisFrame
                || kb.fKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.digit5Key.wasPressedThisFrame)
                Toast("FIGHT OVER: STOP AND PRESS PLAY FOR A NEW FIGHT");   // ★ CHANGED no restart key
            return;
        }

        if (cardsOpen) CardInput(kb);
        else CommandInput(kb);
    }

    // ---------------------------------------------------------------- turns

    // Shebu -> Milo -> Pip -> Brutus -> Shebu. Dogs out of the party (or Brutus switched off) are skipped.
    void NextTurn()
    {
        if (Loop && lab.loopOver) { SetTurn(0, false); return; }   // ★ NEW the fight is over
        if (toBrutus)
        {
            toBrutus = false;
            if (brutusTakesTurns && brutus != null && brutus.TakeTurn()) { brutusTurn = true; return; }
            SetTurn(0, false);
            return;
        }
        if (acting == 0 && MiloIn) { SetTurn(1, false); return; }
        if (acting <= 1 && PipIn) { SetTurn(2, false); return; }
        if (Loop)   // ★ NEW Battle Loop: Brutus's countdown or his Guard Rush (always on, so the loop runs)
        {
            if (lab.LoopBrutusTurn()) brutusTurn = true;
            else SetTurn(0, false);
            return;
        }
        if (brutusTakesTurns && brutus != null && brutus.TakeTurn()) { brutusTurn = true; return; }
        SetTurn(0, false);
    }

    // Retheme the menu for the acting dog and swing the menu cam over to it
    void SetTurn(int member, bool instant)
    {
        if ((member == 1 && !MiloIn) || (member == 2 && !PipIn)) member = 0;
        acting = member;
        page = 0;

        // Shebu's turn: the party gets 1 Energy back, and a heads-up when the finisher is open
        if (acting == 0 && !instant)
        {
            lab.energy = Mathf.Min(lab.energy + (Loop ? lab.loopRoundRefill : 1), lab.maxEnergy);   // ★ CHANGED the loop's refill is a field
            if (lab.offBalance && !Loop) Toast("BRUTUS IS OFF BALANCE: MOON HOWL!");   // ★ CHANGED not in the Battle Loop
        }
        Color accent = Accent;
        string hex = "#" + ColorUtility.ToHtmlStringRGB(accent);

        // Command rows: Shebu has six, Milo five, Pip three
        CommandText[] texts = Texts;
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
        if (commandHint != null) commandHint.text = (Loop ? loopHintText : commandHintText).Replace("#FFB627", hex);   // ★ CHANGED loop hint
        Highlight(0); // ATTACK

        // Move list
        if (listTitle != null) listTitle.color = accent;
        tipEnergy.color = accent;
        cardsOpen = false;
        OpenPage(acting == 2 && !clipTest && !Loop ? 1 : 0);   // ★ CHANGED Pip opens on her attack list in the clip test and the loop
        RefreshEnergy();
        tooltip.anchoredPosition = tipFrom = tipTo; // no slide on the first show

        // Turn tag and party tags
        if (turnLabel != null) turnLabel.text = AbilityLab.NameOf(acting) + "'S TURN";
        if (turnPlate != null) turnPlate.color = accent;
        turnStart = instant ? -10f : Time.unscaledTime;
        SetPartyTag(shebuTag, acting == 0);
        SetPartyTag(miloTag, acting == 1);
        SetPartyTag(pipTag, acting == 2);

        // Menu cam eases over to the new dog (or snaps there at Start)
        if (menuCam != null)
        {
            ShoulderPose(acting == 0 ? shebuSpot : acting == 1 ? miloSpot : pipSpot, out camToPos, out camToRot);
            if (instant) menuCam.transform.SetPositionAndRotation(camToPos, camToRot);
            camFromPos = menuCam.transform.position;
            camFromRot = menuCam.transform.rotation;
            camMoveStart = instant ? -10f : Time.unscaledTime;
        }

        if (acting == 1 && !instant) milo.OnTurnStart();
        inputReadyAt = Time.unscaledTime + inputDelay;

        // ★ NEW Battle Loop: a turn that starts while he's Off balance opens on the hold-up (Q / Esc backs out to the commands)
        if (Loop && !instant && lab.offBalance && !lab.loopOver)
        {
            holdUpGiven = true;
            OpenHoldUp();
        }
    }

    // ★ NEW The OFF BALANCE hold-up: FINISHER or TALK
    void OpenHoldUp()
    {
        cardsOpen = true;
        OpenPage(4);
        lab.ShowHoldUp();
    }

    // ★ NEW Key 5 (or the hold-up's first row): this party's finisher. Ends the fight; the turn passes.
    void TryFinisher()
    {
        if (!lab.offBalance) { Toast("FINISHER: break every lock to knock him Off balance first"); return; }
        if (lab.energy < lab.FinisherCost) { Toast(lab.FinisherName + ": NEEDS " + lab.FinisherCost + " ENERGY (HAVE " + lab.energy + ")"); return; }   // ★ CHANGED Energy
        cardsOpen = false;
        lab.PlayFinisher();
        turnPending = true;
    }

    // ★ NEW Fills the Battle Loop page being opened (the party and the Energy can change between opens)
    void BuildLoopPage()
    {
        if (page == 4)
        {
            holdUpInfos = new[]
            {
                new MoveInfo(lab.FinisherName, finisherHints[lab.FinisherIndex], lab.FinisherCost, "KEY 5", LabKind.Ultimate),
                new MoveInfo("TALK", "Offer what he likes: RESPECT. Wrong = a small drop.", 0, "PICK", LabKind.Gentle),
            };
            return;
        }
        if (page == 5)
        {
            talkInfos = Array.ConvertAll(AbilityLab.favoriteThings, t => new MoveInfo(t,
                !lab.LikesKnown ? "Is this what he likes? Pip's sniff can tell." : t == lab.favorite ? "HIS FAVORITE." : "Not what he likes.",
                0, "PICK", LabKind.Gentle));
            return;
        }
        var ids = new System.Collections.Generic.List<string>();
        foreach (string id in loopMoveIds[acting]) if (lab.LoopMoveShown(id)) ids.Add(id);
        loopIds = ids.ToArray();
        loopInfos = Array.ConvertAll(loopIds, LoopInfo);
    }

    // ★ NEW Row text for a Battle Loop move (its cost is in Energy)   // ★ CHANGED
    MoveInfo LoopInfo(string id)
    {
        int cost = lab.LoopMoveCost(id);
        switch (id)
        {
            case "bite": return new MoveInfo("BITE", "Run in, E on the ring, E again to shake. Breaks FIRM.", cost, "TIMED: E x2", LabKind.Firm);
            case "pounce": return new MoveInfo("POUNCE", "Leap on him, E on the ring and the bounce. Breaks LOUD.", cost, "TIMED: E x2", LabKind.Loud);
            case "bow": return new MoveInfo("PLAY BOW", "Bow and wag, E as the ring closes. Breaks GENTLE.", cost, "TIMED: E", LabKind.Gentle);
            case "sandwich": return new MoveInfo("SANDWICH", "Milo circles behind, one E: both hit. Breaks FIRM + LOUD.", cost, "TIMED: E", LabKind.Special);
            case "headbutt": return new MoveInfo("HEADBUTT", "Heavy run-in, E on the ring. Breaks LOUD.", cost, "TIMED: E", LabKind.Loud);
            case "check": return new MoveInfo("SHOULDER CHECK", "Shoulder first, E on the ring. Breaks FIRM.", cost, "TIMED: E", LabKind.Firm);
            case "block": return new MoveInfo("BODY BLOCK", "Guard: Milo takes the next rush alone. PERFECT = counter.", cost, "E ON HIS RUSH", LabKind.Firm);
            case "nip": return new MoveInfo("NIP", "Puppy nip, E on the ring. Breaks FIRM.", cost, "TIMED: E", LabKind.Firm);
            case "offer": return new MoveInfo("OFFER PANDESAL", "Tap Q to nose it over. Breaks GENTLE.", cost, "TAP Q", LabKind.Gentle);
            default: return new MoveInfo("LEG DASH", "Zip under him: E on three rings, a stagger each.", cost, "TIMED: E x3", LabKind.Special);
        }
    }

    CommandText[] Texts => Loop ? (acting == 0 ? loopShebuCommands : acting == 1 ? loopMiloCommands : loopPipCommands)   // ★ NEW
        : clipTest ? (acting == 0 ? clipShebuCommands : acting == 1 ? clipMiloCommands : clipPipCommands)   // ★ NEW
        : acting == 0 ? shebuCommands : acting == 1 ? miloCommands : pipCommands;

    // Lays the rows out for a page of the move list (it may have a different length) and shows its first move
    void OpenPage(int newPage)
    {
        page = newPage;
        if (Loop) BuildLoopPage();   // ★ NEW
        int count = MenuCount;
        visibleRows = Mathf.Min(count, rows.Length);
        rowHome = new Vector2[rows.Length];
        float top = (visibleRows - 1) * 0.5f * rowSpacing;
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i].root.gameObject.SetActive(i < visibleRows);
            float x = i < rowStagger.Length ? rowStagger[i] : 0f;
            rowHome[i] = new Vector2(x, top - i * rowSpacing);
            rows[i].root.anchoredPosition = rowHome[i];
        }
        string hex = "#" + ColorUtility.ToHtmlStringRGB(Accent);
        if (listHint != null) listHint.text = listHintText.Replace("#FFB627", hex).Replace("1-8", "1-" + Mathf.Min(count, 9))
            + (page < 2 && acting < 2 && !Loop ? "  ·  <color=" + hex + ">TAB</color> PAGE" : "")   // ★ CHANGED !Loop
            + (page == 3 ? "  ·  <color=" + hex + ">M</color> MOOD" : "");
        cardIndex = 0;
        listTop = 0;
        FillRows();
        RefreshCards();
    }

    // Who is in the party: 1 Shebu solo, 2 Shebu + Milo, 3 Shebu + Pip, 4 all three.
    // Dogs out of the party are hidden (their model, label and tag) and skip their turns.
    void SetParty(int mode, bool announce)
    {
        partyMode = mode;
        lab.miloIn = milo != null && (mode == 2 || mode == 4);
        lab.pipIn = pip != null && (mode == 3 || mode == 4);
        if (milo != null)
        {
            milo.ResetMilo();
            milo.miloAnim.gameObject.SetActive(lab.miloIn);
            if (lab.miloIn) milo.ResetMilo();   // back in Idle now its Animator runs again
        }
        if (pip != null)
        {
            pip.ResetPip();
            pip.pipAnim.gameObject.SetActive(lab.pipIn);
            if (lab.pipIn) pip.ResetPip();
        }
        if (miloTag != null) miloTag.gameObject.SetActive(lab.miloIn);
        if (pipTag != null) pipTag.gameObject.SetActive(lab.pipIn);
        if (!announce) return;
        turnPending = false;
        cardsOpen = false;
        SetTurn(0, true);
        string[] names = { "", "SHEBU SOLO", "SHEBU + MILO", "SHEBU + PIP", "SHEBU + MILO + PIP" };
        Toast("PARTY: " + names[mode]);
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
        else if (kb.bKey.wasPressedThisFrame && brutus != null && !Loop)   // ★ CHANGED not in the Battle Loop
        {
            cardsOpen = true;   // the Brutus picker
            OpenPage(2);
        }
        else if (kb.lKey.wasPressedThisFrame && !clipTest && !Loop)   // ★ CHANGED hidden in the clip test and the loop
        {
            cardsOpen = true;   // Dog Language
            OpenPage(3);
        }
        else if (kb.mKey.wasPressedThisFrame && !clipTest && !Loop) CycleMood();   // ★ CHANGED
        else if (Loop && kb.digit5Key.wasPressedThisFrame && !AnyModifier(kb)) TryFinisher();   // ★ NEW key 5: the finisher
        else
        {
            // Each row's letter key
            CommandText[] texts = Texts;
            for (int i = 0; i < commandCount; i++)
                if (CommandKey(kb, texts[i].key)) { UseCommand(i); break; }
        }
    }

    static bool CommandKey(Keyboard kb, string key)
    {
        switch (key)
        {
            case "E": return kb.eKey.wasPressedThisFrame;
            case "Q": return kb.qKey.wasPressedThisFrame;
            case "G": return kb.gKey.wasPressedThisFrame;
            case "H": return kb.hKey.wasPressedThisFrame;   // ★ NEW the Battle Loop hold-up
            case "R": return kb.rKey.wasPressedThisFrame;
            case "T": return kb.tKey.wasPressedThisFrame;
            case "F": return kb.fKey.wasPressedThisFrame;
            case "ESC": return kb.escapeKey.wasPressedThisFrame;
            default: return false;
        }
    }

    // By the row's key: E attack, Q abilities / skills, G body set, R sniff (Shebu) / defend (Milo),
    // T item, Esc run, F pass
    void UseCommand(int index)
    {
        Highlight(index);
        string key = Texts[index].key;
        if (Loop && key == "R")   // ★ NEW Battle Loop sniff: free, the dog keeps the turn (Shebu: mood; Pip: mood + favorite)
        {
            lab.PlayLoopMove(acting == 2 ? "sniff_pip" : "sniff_shebu");
            reopenHoldUp = true;
            return;
        }
        if (Loop && key == "H")   // ★ NEW
        {
            if (lab.offBalance && !lab.loopOver) OpenHoldUp();
            else Toast("HOLD-UP: break every lock to knock him Off balance");
            return;
        }
        if (key == "B" && brutus != null)   // ★ NEW the Brutus picker as a command row
        {
            cardsOpen = true;
            OpenPage(2);
            return;
        }
        if (key == "Q" || key == "G")
        {
            cardsOpen = true;
            OpenPage(key == "G" ? 1 : 0);
            return;
        }

        switch (key)
        {
            case "E":
                if (acting == 0) lab.PlayAttack();
                else if (acting == 1) milo.PlayAttack();
                else pip.PlayAttack();
                turnPending = true;
                break;
            case "R":
                if (acting == 0) lab.PlayAbility(6); // Scent Sight: free, and Shebu keeps his turn
                else { milo.PlayDefend(); turnPending = true; }
                break;
            case "T": Placeholder("ITEM"); break;
            case "ESC": Placeholder("RUN"); break;
            case "F":
                Toast(AbilityLab.NameOf(acting) + " PASSES");
                turnPending = true;
                break;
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
        int count = MenuCount;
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
        else if (kb.qKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)
        {
            if (Loop && page == 5) OpenPage(4);   // ★ NEW TALK backs out to the hold-up
            else cardsOpen = false; // back to the commands
        }
        else if (kb.tabKey.wasPressedThisFrame && page < 2 && acting < 2 && !clipTest && !Loop)   // ★ CHANGED no Tab in the clip test or the loop
        {
            OpenPage(1 - page);   // abilities / skills <-> body set
        }
        else if (kb.mKey.wasPressedThisFrame && !clipTest && !Loop) CycleMood();   // ★ CHANGED
        else if (!AnyModifier(kb)) // Ctrl / Shift / Alt + digits are dev keys   // ★ CHANGED same test, as a helper
        {
            if (Loop && kb.digit5Key.wasPressedThisFrame && count < 5) { TryFinisher(); return; }   // ★ NEW key 5: the finisher
            // Digits pick a move directly
            for (int i = 0; i < count && i < digitKeys.Length; i++)
                if (kb[digitKeys[i]].wasPressedThisFrame) { Pick(i); break; }
        }
    }

    // ★ NEW
    static bool AnyModifier(Keyboard kb) => kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed || kb.leftShiftKey.isPressed
        || kb.rightShiftKey.isPressed || kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;

    // ★ NEW Battle Loop rows: MOVES (pay Energy, the turn passes), HOLD-UP (finisher or TALK), TALK (the turn stays)   // ★ CHANGED
    void PickLoop(int row)
    {
        if (page == 4)
        {
            if (row == 0) TryFinisher();
            else OpenPage(5);
            return;
        }
        cardsOpen = false;
        if (page == 5)
        {
            lab.PlayTalk(row);
            reopenHoldUp = true;   // wrong = the hold-up stays open
            return;
        }
        lab.PlayLoopMove(loopIds[row]);
        turnPending = true;
    }

    // Close the menu, pay the Energy and play the row's move; the turn passes when it's done
    void Pick(int row)
    {
        cardIndex = row;
        RefreshCards();

        // Greyed-out moves only say why
        string why = WhyNot(row);
        if (why != null)
        {
            Toast(why);
            return;
        }
        if (Loop) { PickLoop(row); return; }   // ★ NEW

        cardsOpen = false;
        int move = MoveAt(row);

        // The Brutus picker: he attacks now; no Energy, and the acting dog keeps the turn
        if (page == 2)
        {
            int attackIndex = clipTest ? brutusClipAttacks[move] : BrutusLab.FirstBodyAttack + move;   // ★ NEW
            if (!brutus.Attack(attackIndex)) Toast("BRUTUS CAN'T ATTACK RIGHT NOW");
            return;
        }

        // Dog Language: Brutus's row lines up his Chest Puff (the turn stays); the party's moves hand the turn to Brutus
        if (page == 3)
        {
            if (move == 5)
            {
                brutus.QueueChestPuff();
                Toast("BRUTUS WILL CHEST PUFF NEXT");
                return;
            }
            lab.energy -= InfoAt(row).cost;
            if (move == 3) milo.PlayCurveWalk();
            else lab.PlayDogLanguage(move == 4 ? 3 : move);
            turnPending = toBrutus = true;
            return;
        }

        // ★ NEW Clip test ABILITIES list: one clip move on its own
        if (page == 0 && clipTest)
        {
            if (acting == 0) lab.PlaySingleAttack(move);
            else if (acting == 1) milo.PlaySingleAttack(move);
            else pip.PlayAttack();
            turnPending = true;
            return;
        }

        lab.energy -= InfoAt(row).cost;
        if (page == 1)
        {
            if (acting == 0) lab.lastShebuKind = InfoAt(row).kind;   // Chest Puff reads a Loud one
            if (acting == 0) lab.PlayBody(move);
            else if (acting == 1) milo.PlayBody(move);
            else pip.PlayBody(move);
            turnPending = true;
            return;
        }
        if (acting == 0) lab.PlayAbility(move);
        else milo.PlaySkill(move);
        bool freeLook = acting == 0 && move == 6; // Scent Sight keeps the turn
        if (!freeLook) turnPending = true;
    }

    // Why the row's move can't be used right now, or null if it can
    string WhyNot(int row)
    {
        int move = MoveAt(row);
        if (Loop)   // ★ NEW Battle Loop moves cost Energy   // ★ CHANGED
        {
            int cost = InfoAt(row).cost;
            if (cost <= lab.energy) return null;   // ★ CHANGED
            return page == 4 ? lab.FinisherName + ": NEEDS " + cost + " ENERGY (HAVE " + lab.energy + ")" : "NOT ENOUGH ENERGY (HAVE " + lab.energy + ")";   // ★ CHANGED
        }
        if (InfoAt(row).cost > lab.energy) return "NOT ENOUGH ENERGY";
        if (page == 2 && clipTest && brutusClipAttacks[move] == 8 && !lab.Rage) return "STAMPEDE: Rage Mode first (Shift+F12)";   // ★ NEW
        if (page == 0 && acting == 0 && !clipTest && move == 7 && !lab.offBalance) return "MOON HOWL: knock Brutus Off balance first";
        if (page == 3 && move == 3 && !MiloIn) return "MILO IS NOT IN THE PARTY (Shift+2 / Shift+4)";
        if (page == 3 && move == 4 && !PipIn) return "PIP IS NOT IN THE PARTY (Shift+3 / Shift+4)";
        return null;
    }

    // Header pips: one lit per point of the party's Energy
    int PipValue => lab.energy;   // ★ CHANGED the header pips show Energy in the Battle Loop too (no more CP)

    void RefreshEnergy()
    {
        shownEnergy = PipValue;   // ★ CHANGED
        shownMax = lab.maxEnergy;   // ★ NEW
        // ★ NEW the loop's max is 6 and the scene has 5 pips: copy the last pip, same spacing, as needed
        if (energyPips.Length > 1 && energyPips.Length < lab.maxEnergy)
        {
            var more = new System.Collections.Generic.List<Image>(energyPips);
            Vector2 step = energyPips[1].rectTransform.anchoredPosition - energyPips[0].rectTransform.anchoredPosition;
            while (more.Count < lab.maxEnergy)
            {
                Image last = more[more.Count - 1];
                Image copy = Instantiate(last, last.transform.parent);
                copy.name = "Pip" + more.Count;
                copy.rectTransform.anchoredPosition = last.rectTransform.anchoredPosition + step;
                more.Add(copy);
            }
            energyPips = more.ToArray();
        }
        Color accent = Accent;
        for (int i = 0; i < energyPips.Length; i++)
        {
            energyPips[i].gameObject.SetActive(i < lab.maxEnergy);   // ★ NEW only as many pips as the max
            energyPips[i].color = i < shownEnergy ? accent : new Color(cream.r, cream.g, cream.b, 0.25f);   // ★ CHANGED
        }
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
            bool on = i == cardIndex - listTop;
            RectTransform r = rows[i].root;
            float x = Mathf.Lerp(r.anchoredPosition.x, rowHome[i].x - (on ? selectedJut : 0f), follow);
            r.anchoredPosition = new Vector2(x, rowHome[i].y);
            r.localScale = Vector3.one * (on ? Mathf.Lerp(1f, selectedScale, u) + 0.06f * bump : 1f);
        }
    }

    // Accent plate and black text on the selected row; the tooltip shows that move next to it
    void RefreshCards()
    {
        // Scroll so the selected move is on a row
        if (cardIndex < listTop) { listTop = cardIndex; FillRows(); }
        else if (cardIndex >= listTop + visibleRows) { listTop = cardIndex - visibleRows + 1; FillRows(); }
        int row = cardIndex - listTop;

        Color accent = Accent;
        for (int i = 0; i < rows.Length; i++)
        {
            // Moves that can't be used right now are dimmed
            bool on = i == row;
            bool usable = i >= visibleRows || WhyNot(listTop + i) == null;
            rows[i].plate.color = on ? accent : ink;
            Color text = on ? ink : cream;
            if (!usable) text.a = 0.4f;
            rows[i].label.color = text;
            foreach (Image pip in rows[i].pips) pip.color = on ? ink : accent;
        }
        rows[row].root.SetAsLastSibling(); // drawn over its neighbours
        tooltip.SetAsLastSibling();

        MoveInfo m = InfoAt(cardIndex);
        tipNumber.text = (cardIndex + 1).ToString();
        tipName.text = m.name;
        tipHint.text = m.hint;
        string unit = " ENERGY";   // ★ CHANGED the loop costs Energy too
        tipEnergy.text = m.cost == 0 ? "FREE" : m.cost > PipValue ? "NEED " + m.cost + unit : m.cost + unit;   // ★ CHANGED Energy everywhere
        string kind = "<color=#" + ColorUtility.ToHtmlStringRGB(KindColor(m.kind)) + ">" + m.kind.ToString().ToUpper() + "</color>";
        if (tipKind != null)
        {
            tipKind.text = kind;
            tipInput.text = m.input;
        }
        else tipInput.text = kind + "   " + m.input;
        popStart = Time.unscaledTime;

        // Right edge of the tooltip sits tooltipGap left of the selected (jutted) row
        Vector2 home = rowHome[row];
        float x = home.x - selectedJut - rows[row].root.rect.width * 0.5f * selectedScale - tooltipGap - tooltip.rect.width * 0.5f;
        tipFrom = tooltip.anchoredPosition;
        tipTo = new Vector2(x, home.y);
        tipStart = Time.unscaledTime;
    }

    // Puts the moves from listTop on the rows; the title shows which part of a long list is up
    void FillRows()
    {
        int count = MenuCount;
        for (int i = 0; i < visibleRows; i++)
        {
            MoveInfo m = InfoAt(listTop + i);
            rows[i].number.text = (listTop + i + 1).ToString();
            rows[i].label.text = m.name;
            for (int p = 0; p < rows[i].pips.Length; p++) rows[i].pips[p].gameObject.SetActive(p < m.cost);
        }
        if (listTitle != null)
        {
            string title = Loop ? (page == 4 ? "HOLD-UP" : page == 5 ? "TALK" : "MOVES")   // ★ NEW
                : page == 3 ? "DOG LANGUAGE  <size=60%>vs " + lab.mood + "</size>" : page == 2 ? "BRUTUS" : page == 1 ? "BODY SET" : clipTest || acting == 0 ? "ABILITIES" : "SKILLS";
            if (count > visibleRows) title += "  <size=60%>" + (listTop + 1) + "-" + (listTop + visibleRows) + " / " + count + "</size>";
            listTitle.text = title;
        }
    }

    // M: Brutus's mood goes Proud -> Angry -> Scared -> Proud
    void CycleMood()
    {
        int m = (Array.IndexOf(new[] { "PROUD", "ANGRY", "SCARED" }, lab.mood) + 1) % 3;
        lab.SetMood(m);
        Toast("BRUTUS IS " + lab.mood);
        if (cardsOpen) FillRows();
    }

    Color KindColor(LabKind kind)
    {
        switch (kind)
        {
            case LabKind.Loud: return loudColor;
            case LabKind.Firm: return firmColor;
            case LabKind.Gentle: return gentleColor;
            case LabKind.Special: return specialColor;
            default: return gold;   // Ultimate
        }
    }
}
